using System.Diagnostics;
using System.Text.Json;
using AdrMcp.Models;
using AdrMcp.Services;

namespace AdrMcp.Tests;

public class LintCommandTests
{
    private static (int Code, string Out, string Err) Run(TestEnv env, params string[] args)
    {
        var linter = new AdrLinter(env.Repo, env.Validator, env.Graph, env.CodeLinks, env.Options);
        var o = new StringWriter(); var e = new StringWriter();
        int code = LintCommand.Run(linter, env.Options, args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    private static void Edit(TestEnv env, int id, Action<Adr> change)
    {
        var adr = env.Repo.Find(id.ToString())!;
        change(adr);
        env.Repo.Save(adr);
    }

    [Fact]
    public void Clean_corpus_exits_zero()
    {
        using var env = new TestEnv();
        env.Create("Clean");
        var r = Run(env);
        Assert.Equal(0, r.Code);
        Assert.Equal("adr-mcp lint: 0 error(s), 0 warning(s)", r.Out.TrimEnd().Split('\n')[^1]);
    }

    [Fact]
    public void Dangling_link_is_a_validate_error_with_repo_relative_path()
    {
        using var env = new TestEnv();
        Edit(env, env.Create("Dangling"), a => a.Links.Add(new AdrLink(AdrLinkType.RelatesTo, 99)));
        var r = Run(env);
        Assert.Equal(1, r.Code);
        Assert.Contains("error [validate]", r.Out);
        Assert.Contains("Dangling link", r.Out);
        Assert.StartsWith("docs/adr/", r.Out);
    }

    [Fact]
    public void Missing_code_ref_is_an_error_unless_rejected()
    {
        using var env = new TestEnv();
        int id = env.Create("Stale");
        Edit(env, id, a => a.CodeRefs.Add(new CodeRef("src/missing.cs")));
        var r = Run(env);
        Assert.Equal(1, r.Code);
        Assert.Contains("error [stale-code-ref]", r.Out);
        Assert.Contains("src/missing.cs", r.Out);

        Edit(env, id, a => a.Status = AdrStatus.Rejected);
        Assert.Equal(0, Run(env).Code);
    }

    [Fact]
    public void One_sided_link_is_only_a_warning_until_both_sides_link()
    {
        using var env = new TestEnv();
        int a = env.Create("A"), b = env.Create("B");
        Edit(env, a, x => x.Links.Add(new AdrLink(AdrLinkType.RelatesTo, b)));
        var r = Run(env);
        Assert.Equal(0, r.Code);
        Assert.Contains("warning [one-sided-link]", r.Out);

        Edit(env, b, x => x.Links.Add(new AdrLink(AdrLinkType.RelatesTo, a)));
        Assert.DoesNotContain("one-sided-link", Run(env).Out);
    }

    private static TestEnv StaleEnv()
    {
        var env = new TestEnv();
        Edit(env, env.Create("Stale"), a => a.CodeRefs.Add(new CodeRef("src/missing.cs")));
        return env;
    }

    [Fact]
    public void Json_format_parses_with_counts_and_findings()
    {
        using var env = StaleEnv();
        var r = Run(env, "--format", "json");
        using var doc = JsonDocument.Parse(r.Out);
        Assert.Equal(1, doc.RootElement.GetProperty("errors").GetInt32());
        var f = doc.RootElement.GetProperty("findings")[0];
        Assert.Equal("stale-code-ref", f.GetProperty("check").GetString());
        Assert.Equal("error", f.GetProperty("severity").GetString());
    }

    [Fact]
    public void Github_format_emits_annotations()
    {
        using var env = StaleEnv();
        var r = Run(env, "--format=github");
        Assert.Contains(r.Out.Split('\n'), l => l.StartsWith("::error file=docs/adr/") && l.Contains("title=adr-lint stale-code-ref::"));

        using var env2 = new TestEnv();
        int a = env2.Create("A"), b = env2.Create("B");
        Edit(env2, a, x => x.Links.Add(new AdrLink(AdrLinkType.RelatesTo, b)));
        Assert.Contains("::warning file=", Run(env2, "--format", "github").Out);
    }

    [Fact]
    public void Duplicate_ids_are_reported_not_thrown()
    {
        using var env = new TestEnv();
        env.Create("One");
        var path = Directory.GetFiles(env.Root, "*.md").Single();
        File.Copy(path, Path.Combine(env.Root, "0001-copy.md"));
        var r = Run(env);
        Assert.Equal(1, r.Code);
        Assert.Contains("[validate]", r.Out);
    }

    [Fact]
    public void Github_format_escapes_message_and_properties()
    {
        var f = new LintFinding(1, "a:b,c.md", ValidationSeverity.Error, "x", "50%\nnext");
        var o = LintFormatter.Format([f], "github");
        Assert.Contains("file=a%3Ab%2Cc.md", o);
        Assert.Contains("::50%25%0Anext", o);
    }

    [Fact]
    public void Unknown_format_or_missing_root_exits_two()
    {
        using var env = new TestEnv();
        var r = Run(env, "--format", "yaml");
        Assert.Equal(2, r.Code);
        Assert.Equal("", r.Out);
        Assert.StartsWith("adr-mcp lint:", r.Err);

        Assert.Equal(2, Run(env, "--format").Code); // no value is unknown

        var missing = new AdrOptions(Path.Combine(env.RepoRoot, "nope"), env.RepoRoot);
        var linter = new AdrLinter(env.Repo, env.Validator, env.Graph, env.CodeLinks, missing);
        var e = new StringWriter();
        Assert.Equal(2, LintCommand.Run(linter, missing, [], new StringWriter(), e));
        Assert.StartsWith("adr-mcp lint:", e.ToString());
    }

    private static (int Code, string Out) RunProcess(TestEnv env, params string[] extra)
    {
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardInput = true };
        foreach (var a in new[] { McpServerIntegrationTests.ServerDll(), "lint", "--adr-root", env.Root, "--repo-root", env.RepoRoot }.Concat(extra))
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.StandardInput.Close();
        var output = p.StandardOutput.ReadToEndAsync();
        if (!p.WaitForExit(60_000)) { p.Kill(true); Assert.Fail("lint process did not exit"); }
        return (p.ExitCode, output.Result);
    }

    [Fact]
    public void Lint_honours_the_code_link_provider_option()
    {
        using var env = new TestEnv();
        Directory.CreateDirectory(Path.Combine(env.RepoRoot, "src"));
        File.WriteAllText(Path.Combine(env.RepoRoot, "src", "Svc.cs"), "namespace Demo; // Gone used to live here\npublic class Svc { public void Kept() {} }");
        Edit(env, env.Create("Svc"), a => a.CodeRefs.Add(new CodeRef("src/Svc.cs", "Gone")));

        Assert.Equal(0, RunProcess(env).Code);
        var r = RunProcess(env, "--code-link-provider", "roslyn");
        Assert.Equal(1, r.Code);
        Assert.Contains("[stale-code-ref]", r.Out);
    }

    [Fact]
    public void Built_dll_dispatches_lint_subcommand()
    {
        using var stale = StaleEnv();
        var r = RunProcess(stale);
        Assert.Equal(1, r.Code);
        Assert.Contains("[stale-code-ref]", r.Out);

        using var clean = new TestEnv();
        clean.Create("Clean");
        Assert.Equal(0, RunProcess(clean).Code);
    }
}

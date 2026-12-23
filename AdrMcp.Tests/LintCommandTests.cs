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
}

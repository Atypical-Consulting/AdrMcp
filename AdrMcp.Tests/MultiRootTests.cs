using System.Text.Json;
using AdrMcp.Interfaces;
using AdrMcp.Models;
using AdrMcp.Services;
using AdrMcp.Tools;
using ModelContextProtocol;

namespace AdrMcp.Tests;

public class MultiRootTests
{
    [Fact]
    public void Repeated_adr_root_yields_named_scopes()
    {
        var o = AdrOptions.Resolve(["--adr-root", "a/billing/docs/adr", "--adr-root=auth=x/y"]);
        Assert.True(o.IsMultiRoot);
        Assert.Equal(["billing", "auth"], o.Roots.Select(r => r.Name));
        Assert.EndsWith(Path.Combine("x", "y"), o.Roots[1].Path);
        Assert.Equal(o.Roots[0].Path, o.Root);
    }

    [Fact]
    public void Leaf_name_is_used_when_path_is_not_docs_adr()
    {
        var o = AdrOptions.Resolve(["--adr-root", "decisions/payments", "--adr-root", "other"]);
        Assert.Equal(["payments", "other"], o.Roots.Select(r => r.Name));
    }

    [Fact]
    public void Duplicate_scope_names_throw() =>
        Assert.Throws<ArgumentException>(() =>
            AdrOptions.Resolve(["--adr-root", "a/billing/docs/adr", "--adr-root", "b/billing/docs/adr"]));

    [Fact]
    public void Single_root_is_unchanged()
    {
        var o = AdrOptions.Resolve(["--adr-root", "custom-adrs"]);
        Assert.False(o.IsMultiRoot);
        Assert.Single(o.Roots);
        Assert.Null(o.Roots[0].Name);
        Assert.EndsWith("custom-adrs", o.Root);
    }

    [Fact]
    public void Adr_root_env_list_is_split()
    {
        var o = AdrOptions.Resolve([], name => name == "ADR_ROOT"
            ? string.Join(Path.PathSeparator, "e/one/docs/adr", "e/two/docs/adr") : null);
        Assert.Equal(["one", "two"], o.Roots.Select(r => r.Name));
    }

    private sealed class TwoRoots : IDisposable
    {
        private readonly string _tmp = Path.Combine(Path.GetTempPath(), "adrmcp-tests", Guid.NewGuid().ToString("N"));
        public string Billing { get; }
        public string Auth { get; }
        public IAdrRepository Repo { get; }
        public NavigationTools Navigation { get; }
        public AuthoringTools Authoring { get; }
        public IntelligenceTools Intelligence { get; }

        public TwoRoots()
        {
            Billing = Path.Combine(_tmp, "services", "billing", "docs", "adr");
            Auth = Path.Combine(_tmp, "services", "auth", "docs", "adr");
            Directory.CreateDirectory(Billing);
            Directory.CreateDirectory(Auth);
            var options = new AdrOptions(Billing, _tmp)
            {
                Roots = [new("billing", Billing), new("auth", Auth)]
            };
            Repo = new AdrRepositoryService(options);
            var templates = new AdrTemplateService();
            var embeddings = new LexicalEmbeddingProvider();
            var search = new SearchService(embeddings);
            Navigation = new NavigationTools(Repo, new AdrGraphService(), search);
            Authoring = new AuthoringTools(Repo, templates);
            Intelligence = new IntelligenceTools(Repo, new AdrValidationService(), search,
                new FileSystemCodeLinkProvider(), templates, options);
        }

        public void Write(string root, string fileName, string title)
        {
            var id = int.Parse(fileName[..4]);
            File.WriteAllText(Path.Combine(root, fileName),
                $"---\nid: {id}\ntitle: {title}\nstatus: accepted\ndate: 2026-01-01\n---\n\n# {title}\n\n## Context\n\nc\n\n## Decision\n\nd\n\n## Consequences\n\nq\n");
        }

        public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }
    }

    private static TwoRoots Seeded()
    {
        var t = new TwoRoots();
        t.Write(t.Billing, "0001-bill-one.md", "Bill one");
        t.Write(t.Auth, "0001-auth-one.md", "Auth one");
        return t;
    }

    [Fact]
    public void Repository_loads_scopes_and_resolves_scope_id()
    {
        using var t = Seeded();
        var all = t.Repo.LoadAll();
        Assert.Equal(["billing", "auth"], all.Select(a => a.Scope));
        Assert.Equal("auth", Assert.Single(t.Repo.LoadAll("auth")).Scope);
        Assert.Equal("Auth one", t.Repo.Find("auth/0001")!.Title);
        Assert.Equal("Auth one", t.Repo.Find("auth/auth-one")!.Title);
        var ex = Assert.Throws<McpException>(() => t.Repo.Find("1"));
        Assert.Contains("billing/0001", ex.Message);
        Assert.Contains("auth/0001", ex.Message);
        var unknown = Assert.Throws<McpException>(() => t.Repo.LoadAll("nope"));
        Assert.Contains("billing, auth", unknown.Message);
    }

    [Fact]
    public void Numbering_is_per_scope_and_paths_follow_scope()
    {
        using var t = Seeded();
        t.Write(t.Billing, "0009-bill-nine.md", "Bill nine");
        Assert.Equal(2, t.Repo.NextId("auth"));
        Assert.Equal(10, t.Repo.NextId("billing"));
        Assert.Throws<McpException>(() => t.Repo.NextId());
        Assert.StartsWith(t.Auth, t.Repo.PathFor(new Adr { Id = 2, Slug = "x", Scope = "auth" }));
    }

    [Fact]
    public void Lint_and_graph_do_not_crash_on_duplicate_ids_across_scopes()
    {
        using var t = Seeded();
        var o = new AdrOptions(t.Billing, Path.GetDirectoryName(t.Billing)!) { Roots = [new("billing", t.Billing), new("auth", t.Auth)] };
        var graph = new AdrGraphService();
        var linter = new AdrLinter(t.Repo, new AdrValidationService(), graph, new FileSystemCodeLinkProvider(), o);
        linter.Lint();
        graph.Related(1, t.Repo.LoadAll());
    }

    [Fact]
    public void Validation_treats_same_id_in_different_scopes_as_distinct()
    {
        using var t = Seeded();
        Assert.DoesNotContain("Duplicate ADR id", JsonSerializer.Serialize(t.Intelligence.ValidateAdr()));
    }

    [Fact]
    public void List_adrs_carries_and_filters_scope()
    {
        using var t = Seeded();
        Assert.Equal(["billing", "auth"], t.Navigation.ListAdrs().Select(a => a.Scope));
        Assert.Equal("auth", Assert.Single(t.Navigation.ListAdrs(scope: "auth")).Scope);
        Assert.Equal("auth", t.Navigation.GetAdr("auth/0001").Scope);
    }

    [Fact]
    public void Create_adr_numbers_per_scope_and_requires_scope()
    {
        using var t = Seeded();
        t.Write(t.Billing, "0009-bill-nine.md", "Bill nine");
        t.Authoring.CreateAdr("New", previewOnly: false, scope: "auth");
        Assert.True(File.Exists(Path.Combine(t.Auth, "0002-new.md")));
        Assert.Throws<McpException>(() => t.Authoring.CreateAdr("New"));
        Assert.Equal("auth", t.Authoring.CreateAdr("Cased", previewOnly: false, scope: "AUTH").Changes.Count == 1
            ? t.Repo.LoadAll("auth").Single(a => a.Title == "Cased").Scope : null);
        Assert.Throws<McpException>(() => t.Navigation.ListAdrs(scope: "nope"));
    }

    [Fact]
    public void Supersede_stays_in_scope_and_cross_scope_link_is_refused()
    {
        using var t = Seeded();
        t.Authoring.SupersedeAdr("auth/0001", "Replacement", previewOnly: false);
        Assert.True(File.Exists(Path.Combine(t.Auth, "0002-replacement.md")));
        Assert.Throws<McpException>(() => t.Authoring.LinkAdrs("billing/0001", "auth/0001"));
    }

    [Fact]
    public void Single_root_json_has_no_scope_key()
    {
        using var env = new TestEnv();
        env.Create("Plain");
        var json = JsonSerializer.Serialize(env.Navigation.ListAdrs());
        Assert.DoesNotContain("scope", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("scope", JsonSerializer.Serialize(env.Navigation.GetAdr("1")), StringComparison.OrdinalIgnoreCase);
    }
}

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
        public UtilityTools Utility { get; }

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
            Utility = new UtilityTools(Repo);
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
    public void Supersede_stays_in_scope()
    {
        using var t = Seeded();
        t.Authoring.SupersedeAdr("auth/0001", "Replacement", previewOnly: false);
        Assert.True(File.Exists(Path.Combine(t.Auth, "0002-replacement.md")));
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

    // Both roots hold 0001 mentioning postgres (accepted, same tag, missing code_ref); auth also 0002 relating to 1.
    private static TwoRoots Postgres()
    {
        var t = new TwoRoots();
        const string extra = "tags: [db]\ncode_refs:\n  - path: missing/Nope.cs\n";
        static void W(string root, string file, string title, string extra) =>
            File.WriteAllText(Path.Combine(root, file),
                $"---\nid: {int.Parse(file[..4])}\ntitle: {title}\nstatus: accepted\ndate: 2026-01-01\n{extra}---\n\n# {title}\n\n## Context\n\nWe use postgres for storage.\n\n## Decision\n\nd\n\n## Consequences\n\nq\n");
        W(t.Billing, "0001-use-db.md", "Use db", extra);
        W(t.Auth, "0001-use-db.md", "Use db", extra);
        W(t.Auth, "0002-second.md", "Second", "");
        t.Authoring.LinkAdrs("auth/0002", "auth/0001", previewOnly: false);
        return t;
    }

    [Fact]
    public void Search_carries_and_filters_scope()
    {
        using var t = Postgres();
        Assert.Equal(["auth", "billing"], t.Navigation.SearchAdrs("postgres").Where(h => h.Id == 1).Select(h => h.Scope).Order());
        Assert.Equal("auth", t.Navigation.SearchAdrs("postgres", semantic: true, scope: "auth").First().Scope);
        Assert.All(t.Navigation.SearchAdrs("postgres", scope: "auth"), h => Assert.Equal("auth", h.Scope));
    }

    [Fact]
    public void Index_filters_scope()
    {
        using var t = Postgres();
        Assert.Equal("billing", Assert.Single(t.Navigation.GetAdrIndex("billing")).Scope);
        Assert.All(t.Navigation.GetAdrIndex(), e => Assert.NotNull(e.Scope));
    }

    [Fact]
    public void Related_runs_within_scope()
    {
        using var t = Postgres();
        var r = t.Navigation.FindRelatedAdrs("auth/0001");
        Assert.Equal("auth", r.Scope);
        var e = Assert.Single(r.Incoming);
        Assert.Equal((2, 1, "auth", "auth"), (e.From, e.To, e.FromScope, e.ToScope));
    }

    [Fact]
    public void Graph_nodes_and_edges_carry_scope()
    {
        using var t = Postgres();
        var g = t.Navigation.GetAdrGraph();
        Assert.Equal(3, g.Nodes.Count);
        Assert.All(g.Nodes, n => Assert.NotNull(n.Scope));
        Assert.Contains(g.Edges, e => e.From == 2 && e.To == 1 && e.FromScope == "auth" && e.ToScope == "auth");
        Assert.All(t.Navigation.GetAdrGraph("billing").Nodes, n => Assert.Equal("billing", n.Scope));
    }

    [Fact]
    public void Single_root_read_json_has_no_scope_keys()
    {
        using var env = new TestEnv();
        env.Create("One");
        env.Create("Two");
        env.Authoring.LinkAdrs("1", "2", previewOnly: false);
        foreach (var o in new object[]
        {
            env.Navigation.SearchAdrs("One"), env.Navigation.GetAdrIndex(),
            env.Navigation.FindRelatedAdrs("1"), env.Navigation.GetAdrGraph(),
            env.Intelligence.DetectConflicts(), env.Intelligence.FindStaleAdrs()
        })
        {
            var json = JsonSerializer.Serialize(o);
            Assert.DoesNotContain("scope", json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Intelligence_and_lint_survive_same_id_in_two_scopes()
    {
        using var t = Postgres();
        // identical accepted ADRs in different scopes are not conflicts of each other
        Assert.DoesNotContain(t.Intelligence.DetectConflicts(), c => c.AdrId == 1 && c.OtherId == 1);
        Assert.Equal(["auth", "billing"], t.Intelligence.FindStaleAdrs().Select(s => s.Scope!).Order());
        Assert.Equal(2, t.Intelligence.CoverageReport().Single(c => c.Area == "db").AdrCount);
        Assert.NotNull(t.Intelligence.SuggestAdrFromChange("+++ b/x.cs\n"));
        t.Intelligence.ValidateAdr();

        var o = new AdrOptions(t.Billing, Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(t.Billing)!)!)!)
        { Roots = [new("billing", t.Billing), new("auth", t.Auth)] };
        var linter = new AdrLinter(t.Repo, new AdrValidationService(), new AdrGraphService(), new FileSystemCodeLinkProvider(), o);
        // auth 2 -> 1 has its inverse; billing's lone 0001 must not be confused with auth's
        Assert.DoesNotContain(linter.Lint(), f => f.Check == "one-sided-link");
    }

    [Fact]
    public void Lint_flags_one_sided_link_only_in_its_own_scope()
    {
        using var t = Seeded();
        t.Write(t.Auth, "0002-two.md", "Two");
        t.Write(t.Billing, "0002-two.md", "Two");
        t.Authoring.LinkAdrs("auth/0002", "auth/0001", bidirectional: false, previewOnly: false);
        // billing's 0001/0002 (unlinked) must not mask or duplicate auth's one-sided 2 -> 1
        var o = new AdrOptions(t.Billing, Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(t.Billing)!)!)!) { Roots = [new("billing", t.Billing), new("auth", t.Auth)] };
        var linter = new AdrLinter(t.Repo, new AdrValidationService(), new AdrGraphService(), new FileSystemCodeLinkProvider(), o);
        var f = Assert.Single(linter.Lint(), x => x.Check == "one-sided-link");
        Assert.Contains("auth", f.File);
    }

    [Fact]
    public void Render_index_writes_one_readme_per_root()
    {
        using var t = Postgres();
        var preview = t.Utility.RenderIndex();
        Assert.Equal([Path.Combine(t.Billing, "README.md"), Path.Combine(t.Auth, "README.md")], preview.Changes.Select(c => c.Path));
        Assert.Contains("Use db", preview.Changes[0].Diff);
        Assert.DoesNotContain("Second", preview.Changes[0].Diff);
        Assert.Contains("Second", preview.Changes[1].Diff);
        Assert.Contains("(3 ADRs)", preview.Message);
        Assert.False(File.Exists(Path.Combine(t.Billing, "README.md")));
        t.Utility.RenderIndex(previewOnly: false);
        Assert.True(File.Exists(Path.Combine(t.Billing, "README.md")));
        Assert.True(File.Exists(Path.Combine(t.Auth, "README.md")));
    }

    [Fact]
    public void Render_index_single_scope()
    {
        using var t = Postgres();
        t.Utility.RenderIndex(previewOnly: false, scope: "auth");
        Assert.True(File.Exists(Path.Combine(t.Auth, "README.md")));
        Assert.False(File.Exists(Path.Combine(t.Billing, "README.md")));
        Assert.Throws<McpException>(() => t.Utility.RenderIndex(scope: "nope"));
    }

    private static TwoRoots Linked()
    {
        var t = Seeded();
        t.Write(t.Auth, "0003-auth-three.md", "Auth three");
        t.Authoring.LinkAdrs("billing/0001", "auth/0003", previewOnly: false);
        return t;
    }

    [Fact]
    public void Cross_scope_link_is_written_both_ways()
    {
        using var t = Seeded();
        t.Write(t.Auth, "0003-auth-three.md", "Auth three");
        var bill = Path.Combine(t.Billing, "0001-bill-one.md");
        var auth = Path.Combine(t.Auth, "0003-auth-three.md");
        var (b0, a0) = (File.ReadAllText(bill), File.ReadAllText(auth));
        var preview = t.Authoring.LinkAdrs("billing/0001", "auth/0003");
        Assert.Equal(2, preview.Changes.Count);
        Assert.Contains("billing/0001", preview.Message);
        Assert.Contains("auth/0003", preview.Message);
        Assert.Equal((b0, a0), (File.ReadAllText(bill), File.ReadAllText(auth)));

        t.Authoring.LinkAdrs("billing/0001", "auth/0003", previewOnly: false);
        Assert.Matches(@"target: 3\r?\n\s*scope: auth", File.ReadAllText(bill));
        Assert.Matches(@"target: 1\r?\n\s*scope: billing", File.ReadAllText(auth));
    }

    [Fact]
    public void Same_id_different_scope_is_not_a_self_link()
    {
        using var t = Seeded();
        t.Authoring.LinkAdrs("billing/0001", "auth/0001", previewOnly: false);
        Assert.Throws<McpException>(() => t.Authoring.LinkAdrs("auth/0001", "auth/0001"));
    }

    [Fact]
    public void Cross_scope_link_validates_and_displays()
    {
        using var t = Linked();
        Assert.DoesNotContain("Dangling link", JsonSerializer.Serialize(t.Intelligence.ValidateAdr()));
        Assert.Contains("relates-to -> auth/0003", t.Navigation.GetAdr("billing/0001").Links);

        File.Delete(Path.Combine(t.Auth, "0003-auth-three.md"));
        Assert.Contains(t.Intelligence.ValidateAdr("billing/0001").Single().Issues,
            i => i.Message == "Dangling link: relates-to -> ADR auth/0003 does not exist.");
    }

    [Fact]
    public void Graph_and_related_follow_cross_scope_links()
    {
        using var t = Linked();
        t.Write(t.Auth, "0001-auth-one.md", "Auth one");
        Assert.Contains(t.Navigation.GetAdrGraph().Edges,
            e => e.From == 1 && e.FromScope == "billing" && e.To == 3 && e.ToScope == "auth");
        Assert.Contains(t.Navigation.FindRelatedAdrs("auth/0003").Incoming, e => e.From == 1 && e.FromScope == "billing");
        Assert.Empty(t.Navigation.FindRelatedAdrs("auth/0001").Incoming);
    }

    [Fact]
    public void Single_root_links_render_without_scope_key()
    {
        using var env = new TestEnv();
        env.Create("One");
        env.Create("Two");
        env.Authoring.LinkAdrs("1", "2", previewOnly: false);
        foreach (var f in Directory.GetFiles(env.Root, "*.md"))
            Assert.DoesNotContain("scope:", File.ReadAllText(f));
    }

    [Fact]
    public void Intelligence_tools_filter_by_scope_and_qualify_coverage_ids()
    {
        using var t = Postgres();
        Assert.All(t.Intelligence.FindStaleAdrs(scope: "auth"), s => Assert.Equal("auth", s.Scope));
        Assert.Single(t.Intelligence.FindStaleAdrs(scope: "auth"));
        Assert.All(t.Intelligence.DetectConflicts(scope: "billing"), c => Assert.Equal("billing", c.Scope));
        var all = t.Intelligence.CoverageReport().Single(c => c.Area == "db");
        Assert.Equal(2, all.AdrCount);
        Assert.Contains("billing/0001", all.AdrRefs!);
        Assert.Contains("auth/0001", all.AdrRefs!);
        Assert.Equal(1, t.Intelligence.CoverageReport(scope: "auth").Single(c => c.Area == "db").AdrCount);
        Assert.Throws<McpException>(() => t.Intelligence.CoverageReport(scope: "nope"));
    }

    [Fact]
    public void Single_root_coverage_has_no_refs()
    {
        using var env = new TestEnv();
        env.Create("One");
        Assert.DoesNotContain("AdrRefs", JsonSerializer.Serialize(env.Intelligence.CoverageReport()));
    }

    [Fact]
    public void Scoped_conflicts_include_cross_scope_pairs_and_chain_ignores_them()
    {
        using var t = Seeded();
        t.Authoring.LinkAdrs("billing/0001", "auth/0001", "conflicts-with", previewOnly: false);
        foreach (var scope in new[] { "billing", "auth" })
            Assert.Single(t.Intelligence.DetectConflicts(scope: scope), c => c.Reason.StartsWith("Explicit"));
        Assert.Single(t.Intelligence.DetectConflicts(), c => c.Reason.StartsWith("Explicit"));

        t.Authoring.LinkAdrs("billing/0001", "auth/0001", "superseded-by", previewOnly: false);
        Assert.Empty(t.Navigation.FindRelatedAdrs("billing/0001").SupersessionChain);
    }
}

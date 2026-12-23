using AdrMcp.Models;
using AdrMcp.Services;
using AdrMcp.Tools;

namespace AdrMcp.Tests;

/// <summary>Guards the repo's own docs/adr corpus: valid, resolvable, linked both ways, canonical, indexed.</summary>
public class RepoAdrCorpusTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly AdrRepositoryService Repo =
        new(new AdrOptions(Path.Combine(RepoRoot, "docs", "adr"), RepoRoot));

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AdrMcp.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("AdrMcp.slnx not found above the test binaries.");
    }

    // EnumMap is internal; ponytail: the corpus only uses symmetric and supersession links.
    private static AdrLinkType Inverse(AdrLinkType t) => t switch
    {
        AdrLinkType.Supersedes => AdrLinkType.SupersededBy,
        AdrLinkType.SupersededBy => AdrLinkType.Supersedes,
        _ => t
    };

    private static string Lf(string s) => s.Replace("\r\n", "\n");

    [Fact]
    public void Repo_records_its_architecture_decisions()
    {
        // Portfolio decisions (tagged subject:*) are copied verbatim and keep their portfolio number.
        var own = Repo.LoadAll().Where(a => !a.Tags.Any(t => t.StartsWith("subject:"))).ToList();
        Assert.True(own.Count >= 11);
        Assert.Equal(Enumerable.Range(0, own.Count), own.Select(a => a.Id).OrderBy(i => i));
    }

    [Fact]
    public void Every_repo_adr_has_no_validation_issues()
    {
        var all = Repo.LoadAll();
        var validator = new AdrValidationService();
        var issues = all.SelectMany(a => validator.Validate(a, all).Issues.Select(i => $"ADR {a.Id}: {i.Message}"));
        Assert.Empty(issues);
    }

    [Fact]
    public void Every_repo_code_ref_resolves()
    {
        var provider = new FileSystemCodeLinkProvider();
        var broken = Repo.LoadAll().Where(a => a.Status != AdrStatus.Rejected)
            .SelectMany(a => a.CodeRefs.Where(c => !provider.Resolves(c, RepoRoot)).Select(c => $"ADR {a.Id}: {c.Path}#{c.Symbol}"));
        Assert.Empty(broken);
    }

    [Fact]
    public void Every_repo_link_has_its_inverse()
    {
        var all = Repo.LoadAll();
        var missing = all.SelectMany(a => a.Links
            .Where(l => !all.Any(t => t.Id == l.TargetId && t.Links.Contains(new AdrLink(Inverse(l.Type), a.Id))))
            .Select(l => $"ADR {a.Id} -> {l.TargetId} ({l.Type}) has no inverse"));
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_repo_adr_file_is_canonical()
    {
        foreach (var a in Repo.LoadAll())
            Assert.Equal(Lf(Repo.Render(a)), Lf(Repo.ReadRaw(a)));
    }

    [Fact]
    public void Repo_adr_index_is_up_to_date()
    {
        var diff = new UtilityTools(Repo).RenderIndex(true).Changes[0].Diff;
        var changed = Lf(diff).Split('\n').Skip(2).Where(l => l.StartsWith('+') || l.StartsWith('-')).ToList();
        Assert.True(changed.Count == 0, "docs/adr/README.md is stale:\n" + string.Join("\n", changed));
    }
}

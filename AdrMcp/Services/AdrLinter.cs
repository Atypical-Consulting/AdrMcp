using AdrMcp.Interfaces;
using AdrMcp.Models;

namespace AdrMcp.Services;

/// <summary>Runs every ADR check (validation, link symmetry, code_refs) without the MCP host.</summary>
public sealed class AdrLinter(
    IAdrRepository repo, IAdrValidator validator, IAdrGraphService graph,
    ICodeLinkProvider codeLinks, AdrOptions options)
{
    public IReadOnlyList<LintFinding> Lint()
    {
        var all = repo.LoadAll();
        var byId = all.GroupBy(a => (a.Scope, a.Id)).ToDictionary(g => g.Key, g => g.First()); // duplicate ids are reported by `validate`
        var findings = new List<LintFinding>();
        static string Ref(string? scope, int id) => scope is null ? id.ToString() : $"{scope}/{id}";

        string FileOf(Adr a) => Path.GetRelativePath(options.RepoRoot, repo.PathFor(a)).Replace('\\', '/');

        foreach (var adr in all)
        {
            foreach (var issue in validator.Validate(adr, all).Issues)
                findings.Add(new(adr.Id, FileOf(adr), issue.Severity, "validate", issue.Message));

            if (adr.Status == AdrStatus.Rejected) continue;
            foreach (var r in adr.CodeRefs.Where(r => !codeLinks.Resolves(r, options.RepoRoot)))
                findings.Add(new(adr.Id, FileOf(adr), ValidationSeverity.Error, "stale-code-ref",
                    $"code_ref {r.Path}{(r.Symbol is null ? "" : "#" + r.Symbol)} does not resolve ({codeLinks.Name})"));
        }

        var edges = graph.Build(all).Edges;
        var present = edges.Select(e => (e.FromScope, e.From, e.ToScope, e.To, e.Type)).ToHashSet();
        foreach (var e in edges)
        {
            if (!byId.TryGetValue((e.FromScope, e.From), out var from) || !byId.ContainsKey((e.ToScope, e.To))) continue;
            var inverse = EnumMap.ToWire(EnumMap.Inverse(EnumMap.ParseLinkType(e.Type)));
            if (!present.Contains((e.ToScope, e.To, e.FromScope, e.From, inverse)))
                findings.Add(new(from.Id, FileOf(from), ValidationSeverity.Warning, "one-sided-link",
                    $"{e.Type} -> ADR {Ref(e.ToScope, e.To)} has no inverse {inverse} link on ADR {Ref(e.ToScope, e.To)}"));
        }
        return findings;
    }
}

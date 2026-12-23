using AdrMcp.Interfaces;
using AdrMcp.Models;

namespace AdrMcp.Services;

/// <summary>Builds the typed link graph and traverses supersession chains.</summary>
public sealed class AdrGraphService : IAdrGraphService
{
    public AdrGraph Build(IReadOnlyList<Adr> all)
    {
        var nodes = all
            .Select(a => new AdrGraphNode(a.Id, a.Title, EnumMap.ToWire(a.Status), a.Scope))
            .ToList();

        var edges = all
            .SelectMany(a => a.Links.Select(l => new AdrGraphEdge(a.Id, l.TargetId, EnumMap.ToWire(l.Type), a.Scope, l.TargetScope ?? a.Scope)))
            .ToList();

        return new AdrGraph(nodes, edges);
    }

    public RelatedAdrs Related(int id, IReadOnlyList<Adr> all, string? scope = null)
    {
        var self = all.FirstOrDefault(a => a.Id == id && a.Scope == scope);
        var title = self?.Title ?? $"ADR {id}";

        var outgoing = (self?.Links ?? new())
            .Select(l => new AdrGraphEdge(id, l.TargetId, EnumMap.ToWire(l.Type), self!.Scope, l.TargetScope ?? self.Scope))
            .ToList();

        var incoming = all
            .SelectMany(a => a.Links
                .Where(l => l.TargetId == id && (l.TargetScope ?? a.Scope) == scope)
                .Select(l => new AdrGraphEdge(a.Id, id, EnumMap.ToWire(l.Type), a.Scope, scope)))
            .ToList();

        return new RelatedAdrs(id, title, outgoing, incoming, SupersessionChain(id, all.Where(a => a.Scope == scope).ToList()), self?.Scope);
    }

    /// <summary>Follows 'superseded-by' links forward, so the caller can find the current decision.</summary>
    private static IReadOnlyList<int> SupersessionChain(int id, IReadOnlyList<Adr> all)
    {
        var byId = all.GroupBy(a => a.Id).ToDictionary(g => g.Key, g => g.First()); // duplicate ids across scopes
        var chain = new List<int>();
        var seen = new HashSet<int> { id };
        var current = id;

        while (byId.TryGetValue(current, out var adr))
        {
            // Supersession stays within one scope: a cross-scope superseded-by ends the chain.
            var next = adr.Links.FirstOrDefault(l => l.Type == AdrLinkType.SupersededBy && l.TargetScope is null)?.TargetId;
            if (next is null || !seen.Add(next.Value)) break;
            chain.Add(next.Value);
            current = next.Value;
        }
        return chain;
    }
}

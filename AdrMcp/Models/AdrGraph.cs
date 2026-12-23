using System.Text.Json.Serialization;

namespace AdrMcp.Models;

public sealed record AdrGraphNode(int Id, string Title, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope = null);

public sealed record AdrGraphEdge(int From, int To, string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FromScope = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ToScope = null);

/// <summary>The typed relationship graph across all ADRs.</summary>
public sealed record AdrGraph(IReadOnlyList<AdrGraphNode> Nodes, IReadOnlyList<AdrGraphEdge> Edges);

/// <summary>Incoming and outgoing relations for a single ADR.</summary>
public sealed record RelatedAdrs(
    int Id,
    string Title,
    IReadOnlyList<AdrGraphEdge> Outgoing,
    IReadOnlyList<AdrGraphEdge> Incoming,
    IReadOnlyList<int> SupersessionChain,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope = null);

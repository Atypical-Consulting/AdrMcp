using System.Text.Json.Serialization;

namespace AdrMcp.Models;

/// <summary>A ranked search result over the ADR corpus.</summary>
public sealed record SearchHit(int Id, string Title, double Score, string Snippet,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope = null);

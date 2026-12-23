using AdrMcp.Models;

namespace AdrMcp.Services;

/// <summary>Maps domain <see cref="Adr"/> objects to wire response DTOs.</summary>
internal static class Map
{
    public static AdrSummary Summary(Adr a) =>
        new(a.Id, a.Title, EnumMap.ToWire(a.Status), a.Date == default ? null : a.Date.ToString("yyyy-MM-dd"), a.Tags, a.Scope);

    public static AdrDetail Detail(Adr a, string content) =>
        new(a.Id,
            a.Title,
            EnumMap.ToWire(a.Status),
            a.Date == default ? null : a.Date.ToString("yyyy-MM-dd"),
            a.Deciders,
            a.Tags,
            a.Links.Select(l => l.TargetScope is null ? $"{EnumMap.ToWire(l.Type)} -> {l.TargetId}" : $"{EnumMap.ToWire(l.Type)} -> {l.TargetScope}/{l.TargetId:D4}").ToList(),
            a.CodeRefs,
            content,
            a.Scope);
}

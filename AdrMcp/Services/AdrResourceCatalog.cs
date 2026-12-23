using AdrMcp.Interfaces;
using AdrMcp.Models;
using ModelContextProtocol.Protocol;

namespace AdrMcp.Services;

/// <summary>Builds the concrete <c>resources/list</c> entries (one per ADR) from the repository.</summary>
public static class AdrResourceCatalog
{
    /// <summary>The concrete URI a record is readable at; matches the <c>adr://records/...</c> templates in <c>AdrResources</c>.</summary>
    public static string RecordUri(Adr adr) =>
        adr.Scope is null ? $"adr://records/{adr.Id:D4}" : $"adr://records/{adr.Scope}/{adr.Id:D4}";

    public static IReadOnlyList<Resource> List(IAdrRepository repo)
    {
        var scopes = repo.Scopes.ToList();
        return repo.LoadAll()
            .OrderBy(a => a.Scope is null ? -1 : scopes.IndexOf(a.Scope))
            .ThenBy(a => a.Id)
            .Select(a => new Resource
            {
                Uri = RecordUri(a),
                Name = $"{a.Id:D4} {a.Title}",
                Title = a.Title,
                Description = a.Date == default ? EnumMap.ToWire(a.Status) : $"{EnumMap.ToWire(a.Status)}, {a.Date:yyyy-MM-dd}",
                MimeType = "text/markdown"
            }).ToList();
    }
}

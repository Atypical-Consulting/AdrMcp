using AdrMcp.Interfaces;
using AdrMcp.Tools;
using ModelContextProtocol.Protocol;

namespace AdrMcp.Services;

/// <summary>Builds the concrete <c>resources/list</c> entries (one per ADR) from the repository.</summary>
public static class AdrResourceCatalog
{
    public static IReadOnlyList<Resource> List(IAdrRepository repo)
    {
        var scopes = repo.Scopes.ToList();
        return repo.LoadAll()
            .OrderBy(a => a.Scope is null ? -1 : scopes.IndexOf(a.Scope))
            .ThenBy(a => a.Id)
            .Select(a => new Resource
            {
                Uri = AdrResources.RecordUri(a),
                Name = $"{a.Id:D4} {a.Title}",
                Title = a.Title,
                Description = a.Date == default ? EnumMap.ToWire(a.Status) : $"{EnumMap.ToWire(a.Status)}, {a.Date:yyyy-MM-dd}",
                MimeType = "text/markdown"
            }).ToList();
    }
}

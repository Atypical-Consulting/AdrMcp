using System.ComponentModel;
using System.Text.Json;
using AdrMcp.Interfaces;
using AdrMcp.Models;
using AdrMcp.Services;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AdrMcp.Tools;

/// <summary>Read-only MCP resources: individual ADRs, the decision index and the relationship graph.</summary>
[McpServerResourceType]
public sealed class AdrResources(IAdrRepository repo, IAdrGraphService graph)
{
    /// <summary>The concrete URI a record is readable at; matches the <c>adr://records/...</c> templates below.</summary>
    public static string RecordUri(Adr adr) =>
        adr.Scope is null ? $"adr://records/{adr.Id:D4}" : $"adr://records/{adr.Scope}/{adr.Id:D4}";

    [McpServerResource(UriTemplate = "adr://records/{id}", Name = "adr", MimeType = "text/markdown")]
    [Description("One Architectural Decision Record as Markdown, by id (e.g. 1 or 0001) or slug.")]
    public string Record([Description("ADR id or slug.")] string id)
    {
        var raw = repo.ReadRaw(repo.Find(id) ?? throw new McpException($"ADR '{id}' not found."));
        return raw.Length > 0 ? raw : throw new McpException($"ADR '{id}' has no content on disk.");
    }

    [McpServerResource(UriTemplate = "adr://records/{scope}/{id}", Name = "adr_scoped", MimeType = "text/markdown")]
    [Description("One ADR in a named scope (multi-root servers), e.g. adr://records/billing/0007.")]
    public string ScopedRecord([Description("Scope (ADR root) name.")] string scope, [Description("ADR id or slug.")] string id) =>
        Record($"{scope}/{id}");

    [McpServerResource(UriTemplate = "adr://index", Name = "adr_index", MimeType = "text/markdown")]
    [Description("The decision index: a Markdown table of every ADR (id, title, status, date).")]
    public string Index() => AdrIndexMarkdown.Render(repo.LoadAll());

    [McpServerResource(UriTemplate = "adr://graph", Name = "adr_graph", MimeType = "application/json")]
    [Description("The ADR relationship graph (nodes + typed edges) as JSON.")]
    public string Graph() => JsonSerializer.Serialize(graph.Build(repo.LoadAll()), McpJsonUtilities.DefaultOptions);
}

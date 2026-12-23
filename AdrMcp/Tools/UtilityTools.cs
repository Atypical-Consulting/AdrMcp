using System.ComponentModel;
using System.Text;
using AdrMcp.Interfaces;
using AdrMcp.Models;
using AdrMcp.Services;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AdrMcp.Tools;

/// <summary>Export and diff utilities.</summary>
[McpServerToolType]
public sealed class UtilityTools
{
    private readonly IAdrRepository _repo;

    public UtilityTools(IAdrRepository repo) => _repo = repo;

    [McpServerTool(Name = "render_index", Destructive = true, Idempotent = true)]
    [Description("Regenerate the browsable decision index (README.md in the ADR folder; one per root on multi-root servers). Preview-by-default.")]
    public MutationResult RenderIndex(
        [Description("Preview only (default true). Set false to write README.md.")] bool previewOnly = true,
        [Description("Only render this scope's index (multi-root servers).")] string? scope = null)
    {
        var commit = !previewOnly;
        if (_repo.Scopes.Count == 0 && scope is null)
        {
            var all = _repo.LoadAll();
            return Authoring.Result(commit, $"render decision index ({all.Count} ADRs)", RenderOne(all, _repo.AdrRoot, commit));
        }

        var changes = new List<FileChange>();
        var total = 0;
        foreach (var s in scope is null ? _repo.Scopes : [scope])
        {
            var adrs = _repo.LoadAll(s); // validates the scope name
            total += adrs.Count;
            changes.Add(RenderOne(adrs, _repo.RootFor(s), commit));
        }
        return Authoring.Result(commit, $"render decision index ({total} ADRs)", changes.ToArray());
    }

    private static FileChange RenderOne(IReadOnlyList<Adr> all, string root, bool commit)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Architectural Decision Records");
        sb.AppendLine();
        sb.AppendLine("| ID | Title | Status | Date |");
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var a in all.OrderBy(a => a.Id))
        {
            var date = a.Date == default ? "" : a.Date.ToString("yyyy-MM-dd");
            sb.AppendLine($"| {a.Id:D4} | [{a.Title}]({a.FileName}) | {EnumMap.ToWire(a.Status)} | {date} |");
        }
        var proposed = sb.ToString().Replace("\r\n", "\n").TrimEnd() + "\n";

        var path = Path.Combine(root, "README.md");
        var current = File.Exists(path) ? File.ReadAllText(path) : "";
        var diff = DiffUtil.Unified(current, proposed, "README.md");

        if (commit)
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(path, proposed, new UTF8Encoding(false));
        }

        return new FileChange(path, commit ? $"wrote {path}" : $"would write {path}", diff);
    }

    [McpServerTool(Name = "diff_adr", ReadOnly = true, Idempotent = true)]
    [Description("Diff two ADRs' bodies, or (when 'other' is omitted) diff an ADR's on-disk file against its canonical rendering to reveal formatting drift.")]
    public string DiffAdr(
        [Description("ADR id or slug.")] string idOrSlug,
        [Description("Optional second ADR id or slug to diff against.")] string? other = null)
    {
        var adr = _repo.Find(idOrSlug) ?? throw new McpException($"ADR '{idOrSlug}' not found.");

        if (!string.IsNullOrWhiteSpace(other))
        {
            var b = _repo.Find(other) ?? throw new McpException($"ADR '{other}' not found.");
            return DiffUtil.Unified(adr.Body, b.Body, $"ADR {adr.Id:D4} vs ADR {b.Id:D4}");
        }

        return DiffUtil.Unified(_repo.ReadRaw(adr), _repo.Render(adr), adr.FileName);
    }
}

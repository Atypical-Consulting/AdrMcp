using System.Text;
using AdrMcp.Models;

namespace AdrMcp.Services;

/// <summary>Renders the decision index table; <paramref name="local"/> = a README inside one root (bare ids, relative links). Shared by <c>render_index</c> and the <c>adr://index</c> resource.</summary>
public static class AdrIndexMarkdown
{
    public static string Render(IReadOnlyList<Adr> all, bool local = false)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Architectural Decision Records");
        sb.AppendLine();
        sb.AppendLine("| ID | Title | Status | Date |");
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var a in all.OrderBy(a => a.Scope, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Id))
        {
            var date = a.Date == default ? "" : a.Date.ToString("yyyy-MM-dd");
            var id = local || a.Scope is null ? $"{a.Id:D4}" : $"{a.Scope}/{a.Id:D4}";
            sb.AppendLine($"| {id} | {(local || a.Scope is null ? $"[{a.Title}]({a.FileName})" : a.Title)} | {EnumMap.ToWire(a.Status)} | {date} |");
        }
        return sb.ToString().Replace("\r\n", "\n").TrimEnd() + "\n";
    }
}

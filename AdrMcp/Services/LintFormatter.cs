using System.Text.Json;
using AdrMcp.Models;

namespace AdrMcp.Services;

public static class LintFormatter
{
    public static string Format(IReadOnlyList<LintFinding> findings, string format)
    {
        int errors = findings.Count(f => f.Severity == ValidationSeverity.Error);
        int warnings = findings.Count - errors;
        string summary = $"adr-mcp lint: {errors} error(s), {warnings} warning(s)";
        static string Sev(LintFinding f) => f.Severity == ValidationSeverity.Error ? "error" : "warning";

        switch (format)
        {
            case "text":
                return string.Concat(findings.Select(f =>
                    $"{f.File}: {Sev(f)} [{f.Check}] ADR {f.AdrId:D4}: {f.Message}\n")) + summary + "\n";
            case "json":
                return JsonSerializer.Serialize(new
                {
                    errors,
                    warnings,
                    findings = findings.Select(f => new { f.AdrId, f.File, severity = Sev(f), f.Check, f.Message }),
                }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }) + "\n";
            case "github":
                return string.Concat(findings.Select(f =>
                    $"::{Sev(f)} file={Escape(f.File, true)},title={Escape("adr-lint " + f.Check, true)}::{Escape(f.Message, false)}\n"))
                    + summary + "\n";
            default:
                throw new ArgumentException($"unknown format '{format}'", nameof(format));
        }
    }

    // GitHub workflow-command escaping: data escapes % \r \n; properties also escape : and ,.
    private static string Escape(string v, bool property)
    {
        v = v.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
        return property ? v.Replace(":", "%3A").Replace(",", "%2C") : v;
    }
}

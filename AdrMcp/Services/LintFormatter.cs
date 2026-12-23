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
            default:
                throw new ArgumentException($"unknown format '{format}'", nameof(format));
        }
    }
}

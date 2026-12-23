using AdrMcp.Models;
using AdrMcp.Services;

namespace AdrMcp;

/// <summary>Entry point for <c>adr-mcp lint</c>. Exit: 0 clean, 1 errors found, 2 usage error.</summary>
public static class LintCommand
{
    public static int Run(AdrLinter linter, AdrOptions options, string[] args, TextWriter stdout, TextWriter stderr)
    {
        string format = AdrOptions.ArgValue(args, "--format")
                        ?? (args.Contains("--format", StringComparer.OrdinalIgnoreCase) ? "" : "text");
        if (!Directory.Exists(options.Root))
        {
            stderr.WriteLine($"adr-mcp lint: ADR root not found: {options.Root}");
            return 2;
        }

        var findings = linter.Lint();
        string output;
        try { output = LintFormatter.Format(findings, format); }
        catch (ArgumentException)
        {
            stderr.WriteLine($"adr-mcp lint: unknown --format '{format}' (expected text, json or github)");
            return 2;
        }
        stdout.Write(output);
        return findings.Any(f => f.Severity == ValidationSeverity.Error) ? 1 : 0;
    }
}

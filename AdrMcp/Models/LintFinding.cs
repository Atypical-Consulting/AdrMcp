namespace AdrMcp.Models;

/// <summary>One problem reported by <c>adr-mcp lint</c>.</summary>
public sealed record LintFinding(int AdrId, string File, ValidationSeverity Severity, string Check, string Message);

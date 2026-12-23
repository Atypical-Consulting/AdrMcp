namespace AdrMcp.Models;

/// <summary>A directed, typed link from one ADR to another (by target id; <c>TargetScope</c> null = same scope as the source).</summary>
public sealed record AdrLink(AdrLinkType Type, int TargetId, string? TargetScope = null);

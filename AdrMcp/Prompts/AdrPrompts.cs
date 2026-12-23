using System.ComponentModel;
using System.Text;
using ModelContextProtocol.Server;

namespace AdrMcp.Prompts;

/// <summary>
/// The bundled Claude skills (<c>.claude/skills/adr-*</c>) served as MCP prompts. The skill files are
/// embedded in the assembly at build time, so they stay the single source of the prompt text.
/// </summary>
[McpServerPromptType]
public static class AdrPrompts
{
    /// <summary>The embedded <c>SKILL.md</c> text with line endings normalised to <c>\n</c>.</summary>
    public static string RawSkill(string skill)
    {
        using var stream = typeof(AdrPrompts).Assembly.GetManifestResourceStream($"skills/{skill}.md")
            ?? throw new InvalidOperationException($"Embedded skill '{skill}' not found");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n");
    }

    /// <summary>The skill text without its leading YAML frontmatter (Claude Code routing metadata).</summary>
    public static string SkillBody(string skill)
    {
        var text = RawSkill(skill);
        if (text.StartsWith("---\n", StringComparison.Ordinal))
        {
            var end = text.IndexOf("\n---\n", 3, StringComparison.Ordinal);
            if (end >= 0) text = text[(end + 5)..];
        }
        return text.Trim();
    }

    [McpServerPrompt(Name = "adr-author")]
    [Description("Guided authoring of a new ADR: decide if it warrants a record, frame Context/Decision/Consequences, draft with create_adr.")]
    public static string Author(
        [Description("Working title of the decision (optional).")] string? title = null,
        [Description("What prompted the decision (optional).")] string? context = null)
        => Compose("adr-author", ("Decision title", title), ("Context", context));

    [McpServerPrompt(Name = "adr-review")]
    [Description("Structural and substantive review of an existing ADR against a rubric.")]
    public static string Review(
        [Description("ADR id, slug, or scope/id on multi-root servers (e.g. billing/0007) to review.")] string idOrSlug)
        => Compose("adr-review", ("ADR to review", Required(idOrSlug)));

    [McpServerPrompt(Name = "adr-supersede")]
    [Description("Retire or replace a decision with the correct lifecycle move and bidirectional links.")]
    public static string Supersede(
        [Description("ADR id, slug, or scope/id on multi-root servers (e.g. billing/0007) being retired or replaced.")] string idOrSlug,
        [Description("Title of the replacing decision (optional).")] string? newTitle = null)
        => Compose("adr-supersede", ("ADR to retire", Required(idOrSlug)), ("Replacement title", newTitle));

    private static string Required(string value)
        => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("idOrSlug is required.", nameof(value)) : value;

    private static string Compose(string skill, params (string Label, string? Value)[] args)
    {
        var body = SkillBody(skill);
        var lines = args.Where(a => !string.IsNullOrWhiteSpace(a.Value)).Select(a => $"- {a.Label}: {a.Value}").ToList();
        return lines.Count == 0 ? body : $"{body}\n\n## Request\n\n{string.Join("\n", lines)}";
    }
}

using AdrMcp.Interfaces;
using AdrMcp.Models;

namespace AdrMcp.Services;

/// <summary>Renders ADR bodies for the supported templates (MADR 4.0 default, Nygard classic, Y-statement).</summary>
public sealed class AdrTemplateService : IAdrTemplateService
{
    private const string Placeholder = "_To be documented._";

    public string Render(TemplateKind kind, AdrDraft draft) => kind switch
    {
        TemplateKind.Nygard => RenderNygard(draft),
        TemplateKind.YStatement => RenderYStatement(draft),
        _ => RenderMadr(draft)
    };

    public IReadOnlyList<string> RequiredSections(TemplateKind kind) => kind switch
    {
        TemplateKind.Nygard or TemplateKind.YStatement => new[] { "Context", "Decision", "Consequences" },
        _ => new[] { "Context and Problem Statement", "Decision Outcome", "Consequences" }
    };

    private static string RenderMadr(AdrDraft d)
    {
        var options = d.Options is { Count: > 0 }
            ? string.Join("\n", d.Options.Select(o => $"- {o}"))
            : "- _Option 1_\n- _Option 2_";

        return $"""
        # {d.Title}

        ## Context and Problem Statement

        {Or(d.Context)}

        ## Considered Options

        {options}

        ## Decision Outcome

        {Or(d.Decision)}

        ## Consequences

        {Or(d.Consequences)}
        """;
    }

    private static string RenderNygard(AdrDraft d) => $"""
        # {d.Title}

        ## Context

        {Or(d.Context)}

        ## Decision

        {Or(d.Decision)}

        ## Consequences

        {Or(d.Consequences)}
        """;

    private static string RenderYStatement(AdrDraft d)
    {
        static string Clause(string? s, string placeholder) =>
            string.IsNullOrWhiteSpace(s) ? placeholder : s.Trim().TrimEnd('.', ' ');

        var neglected = d.Options is { Count: > 0 }
            ? string.Join(", ", d.Options.Select(o => o.Trim()))
            : "_other options_";

        return $"""
        # {d.Title}

        ## Context

        {Or(d.Context)}

        ## Decision

        In the context of {Clause(d.Context, "_use case_")}, facing _concern_, we decided for {Clause(d.Decision, "_chosen option_")} and neglected {neglected}, to achieve _quality_, accepting {Clause(d.Consequences, "_downside_")}.

        ## Consequences

        {Or(d.Consequences)}
        """;
    }

    private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? Placeholder : s.Trim();
}

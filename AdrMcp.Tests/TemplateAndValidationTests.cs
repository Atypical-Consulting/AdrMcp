using AdrMcp.Models;
using AdrMcp.Services;

namespace AdrMcp.Tests;

public class TemplateAndValidationTests
{
    [Theory]
    [InlineData(TemplateKind.Madr, "Context and Problem Statement", "Decision Outcome", "Consequences")]
    [InlineData(TemplateKind.Nygard, "Context", "Decision", "Consequences")]
    [InlineData(TemplateKind.YStatement, "Context", "Decision", "Consequences")]
    public void Templates_render_required_sections(TemplateKind kind, string s1, string s2, string s3)
    {
        var svc = new AdrTemplateService();
        var body = svc.Render(kind, new AdrDraft("A title"));

        Assert.StartsWith("# A title", body);
        Assert.Contains($"## {s1}", body);
        Assert.Contains($"## {s2}", body);
        Assert.Contains($"## {s3}", body);
    }

    [Fact]
    public void YStatement_renders_the_sentence_with_neglected_options()
    {
        var body = new AdrTemplateService().Render(TemplateKind.YStatement,
            new AdrDraft("Use PostgreSQL", "a multi-tenant SaaS", "PostgreSQL", "running our own backups.",
                new[] { "MongoDB", "MySQL" }));

        Assert.Contains("## Context", body);
        Assert.Contains("## Decision", body);
        Assert.Contains("## Consequences", body);
        Assert.Contains("In the context of a multi-tenant SaaS, facing _concern_, we decided for PostgreSQL and neglected MongoDB, MySQL, to achieve _quality_, accepting running our own backups.", body);
    }

    [Fact]
    public void YStatement_empty_draft_uses_placeholders()
    {
        var body = new AdrTemplateService().Render(TemplateKind.YStatement, new AdrDraft("T"));
        Assert.Contains("In the context of _use case_, facing _concern_, we decided for _chosen option_ and neglected _other options_, to achieve _quality_, accepting _downside_.", body);
    }

    [Theory]
    [InlineData("y-statement")]
    [InlineData("ystatement")]
    [InlineData("y")]
    [InlineData("Y-Statement")]
    public void CreateAdr_selects_the_y_statement_template(string template)
    {
        using var env = new TestEnv();
        var result = env.Authoring.CreateAdr("Use PostgreSQL", "a multi-tenant SaaS", "PostgreSQL",
            "running our own backups.", template, options: new[] { "MongoDB", "MySQL" });

        Assert.Contains("we decided for PostgreSQL and neglected MongoDB, MySQL", Assert.Single(result.Changes).Diff);
    }

    [Fact]
    public void YStatement_adr_validates_without_errors()
    {
        using var env = new TestEnv();
        env.Create("Y ADR", template: "y-statement");

        var results = env.Intelligence.ValidateAdr();
        Assert.All(results, r => Assert.DoesNotContain(r.Issues, i => i.Severity == ValidationSeverity.Error));
    }

    [Fact]
    public void Generated_adr_validates_clean()
    {
        using var env = new TestEnv();
        env.Create("A well-formed decision");

        var results = env.Intelligence.ValidateAdr();
        Assert.All(results, r => Assert.True(r.IsValid, string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    [Fact]
    public void Validator_flags_missing_sections()
    {
        using var env = new TestEnv();
        var adr = new Adr { Id = 1, Slug = "bare", Title = "Bare", Body = "# Bare\n\nNo sections here.\n" };

        var result = env.Validator.Validate(adr, new[] { adr });
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Message.Contains("Missing required section"));
    }

    [Fact]
    public void Validator_flags_dangling_links()
    {
        using var env = new TestEnv();
        var id = env.Create("Real decision");
        var adr = env.Repo.Find(id.ToString())!;
        adr.Links.Add(new AdrLink(AdrLinkType.RelatesTo, 999));

        var result = env.Validator.Validate(adr, env.Repo.LoadAll());
        Assert.Contains(result.Issues, i =>
            i.Severity == ValidationSeverity.Error && i.Message.Contains("Dangling link"));
    }
}

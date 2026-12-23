using System.Reflection;
using AdrMcp.Prompts;
using ModelContextProtocol.Server;

namespace AdrMcp.Tests;

public class PromptTests
{
    private static string SkillsDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AdrMcp.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("AdrMcp.slnx not found"), ".claude", "skills");
    }

    private static List<(string Name, string Path)> SkillFiles()
        => Directory.GetDirectories(SkillsDir(), "adr-*")
            .Select(d => (System.IO.Path.GetFileName(d), System.IO.Path.Combine(d, "SKILL.md"))).ToList();

    [Fact]
    public void Every_skill_is_embedded_verbatim()
    {
        var skills = SkillFiles();
        Assert.NotEmpty(skills);
        foreach (var (name, path) in skills)
            Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), AdrPrompts.RawSkill(name));
    }

    [Fact]
    public void Skill_body_has_no_frontmatter()
        => Assert.StartsWith("# Reviewing an ADR", AdrPrompts.SkillBody("adr-review"));

    [Fact]
    public void Unknown_skill_throws()
        => Assert.Throws<InvalidOperationException>(() => AdrPrompts.SkillBody("nope"));

    [Fact]
    public void Review_includes_skill_and_target()
    {
        var text = AdrPrompts.Review("billing/0007");
        Assert.StartsWith(AdrPrompts.SkillBody("adr-review"), text);
        Assert.Contains("## Request", text);
        Assert.Contains("billing/0007", text);
    }

    [Fact]
    public void Blank_target_is_rejected()
        => Assert.Throws<ArgumentException>(() => AdrPrompts.Review(" "));

    [Fact]
    public void Author_without_arguments_is_the_bare_skill()
        => Assert.Equal(AdrPrompts.SkillBody("adr-author"), AdrPrompts.Author());

    [Fact]
    public void Supersede_includes_new_title()
    {
        var text = AdrPrompts.Supersede("3", "Adopt NATS");
        Assert.Contains("3", text);
        Assert.Contains("Adopt NATS", text);
    }

    [Fact]
    public void Every_skill_directory_has_a_prompt()
    {
        var promptNames = typeof(AdrPrompts).GetMethods()
            .Select(m => m.GetCustomAttribute<McpServerPromptAttribute>()?.Name)
            .OfType<string>().Order().ToList();
        Assert.Equal(SkillFiles().Select(s => s.Name).Order().ToList(), promptNames);
    }
}

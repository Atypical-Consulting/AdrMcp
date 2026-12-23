using AdrMcp.Models;

namespace AdrMcp.Tests;

public class Log4brainsParsingTests
{
    private const string Log4brainsAdr = """
        # Use Log4brains to manage the ADRs

        - Status: accepted
        - Deciders: Alice, Bob
        - Date: 2024-01-15
        - Tags: doc, process

        Technical Story: https://example.com/issue/1

        ## Context and Problem Statement

        We need to record decisions.

        ## Decision Outcome

        Use Log4brains.

        ## Consequences

        More docs.
        """;

    private static string Write(TestEnv env, string name, string text)
    {
        var path = Path.Combine(env.Root, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void Parses_log4brains_bullets()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md", Log4brainsAdr);

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(1, adr.Id);
        Assert.Equal(AdrStatus.Accepted, adr.Status);
        Assert.Equal(new DateOnly(2024, 1, 15), adr.Date);
        Assert.Equal(new[] { "doc", "process" }, adr.Tags);
        Assert.Equal(new[] { "Alice", "Bob" }, adr.Deciders);
        Assert.Equal("Use Log4brains to manage the ADRs", adr.Title);
    }

    [Fact]
    public void Superseded_by_bullet_records_the_link()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md",
            Log4brainsAdr.Replace("- Status: accepted", "- Status: superseded by [20240120-use-adrmcp](20240120-use-adrmcp.md)"));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(AdrStatus.Superseded, adr.Status);
        Assert.Contains(adr.Links, l => l.Type == AdrLinkType.SupersededBy && l.TargetId == 20240120);
    }

    [Fact]
    public void Filename_date_is_the_fallback()
    {
        using var env = new TestEnv();
        Write(env, "20230301-foo.md", Log4brainsAdr.Replace("- Date: 2024-01-15\n", ""));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(new DateOnly(2023, 3, 1), adr.Date);
    }

    [Fact]
    public void Invalid_filename_date_yields_no_date_without_throwing()
    {
        using var env = new TestEnv();
        Write(env, "99999999-x.md", Log4brainsAdr.Replace("- Date: 2024-01-15\n", ""));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(default, adr.Date);
    }

    [Fact]
    public void Draft_and_mixed_tag_separators()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md",
            Log4brainsAdr.Replace("- Status: accepted", "- Status: draft").Replace("doc, process", "doc, process arch"));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(AdrStatus.Proposed, adr.Status);
        Assert.Equal(new[] { "doc", "process", "arch" }, adr.Tags);
    }

    [Fact]
    public void Star_bullets_and_html_comments_are_accepted()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md",
            Log4brainsAdr.Replace("- Status: accepted", "* STATUS: accepted <!-- optional -->"));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(AdrStatus.Accepted, adr.Status);
    }

    [Fact]
    public void Set_status_upgrades_a_log4brains_file_in_place()
    {
        using var env = new TestEnv();
        var path = Write(env, "20240115-use-log4brains.md", Log4brainsAdr);

        var preview = env.Authoring.SetStatus("20240115-use-log4brains", "deprecated");
        Assert.False(preview.Committed);
        Assert.Contains("+status: deprecated", preview.Changes[0].Diff);
        Assert.Equal(Log4brainsAdr, File.ReadAllText(path));

        env.Authoring.SetStatus("20240115-use-log4brains", "deprecated", previewOnly: false);

        Assert.Equal(path, Assert.Single(Directory.GetFiles(env.Root, "*.md")));
        var raw = File.ReadAllText(path).Replace("\r\n", "\n");
        Assert.StartsWith("---\n", raw);
        Assert.Contains("status: deprecated", raw);
        Assert.Contains("date: 2024-01-15", raw);
        Assert.Contains("- Alice", raw);
        Assert.Contains("- doc", raw);
        Assert.Contains("Technical Story: https://example.com/issue/1", raw);
    }

    [Fact]
    public void Validate_reports_no_date_warning_for_a_log4brains_file()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md", Log4brainsAdr);
        var adr = env.Repo.Find("20240115-use-log4brains")!;

        var result = env.Validator.Validate(adr, env.Repo.LoadAll());

        Assert.DoesNotContain(result.Issues, i => i.Message == "ADR has no date.");
    }

    [Fact]
    public void Blank_status_bullet_falls_back_to_the_status_section()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md",
            Log4brainsAdr.Replace("- Status: accepted", "- Status:").Replace("## Consequences", "## Status\n\nAccepted\n\n## Consequences"));

        var adr = Assert.Single(env.Repo.LoadAll());

        Assert.Equal(AdrStatus.Accepted, adr.Status);
    }

    [Fact]
    public void Same_day_files_get_distinct_ids_and_NextId_stays_small()
    {
        using var env = new TestEnv();
        Write(env, "20240115-b.md", "# B\n\n- Status: accepted\n");
        Write(env, "20240115-a.md", "# A\n\n- Status: accepted\n");
        Write(env, "0001-plain.md", "# Plain\n\n## Status\n\nAccepted\n");
        Write(env, "0002-plain2.md", "# Plain2\n\n## Status\n\nAccepted\n");

        var all = env.Repo.LoadAll();

        Assert.Equal(4, all.Select(a => a.Id).Distinct().Count());
        Assert.Equal(3, env.Repo.Find("20240115-a")!.Id);
        Assert.Equal(4, env.Repo.Find("20240115-b.md")!.Id);
        Assert.Equal(5, env.Repo.NextId());
    }

    [Fact]
    public void Date_prefixed_file_resolves_by_slug_stem_file_name_and_id()
    {
        using var env = new TestEnv();
        Write(env, "20240115-use-log4brains.md", Log4brainsAdr);

        Assert.Equal(1, env.Repo.Find("use-log4brains")!.Id);
        Assert.Equal(1, env.Repo.Find("20240115-use-log4brains")!.Id);
        Assert.Equal(1, env.Repo.Find("20240115-use-log4brains.md")!.Id);
        Assert.Equal(1, env.Repo.Find("1")!.Id);
    }

    [Fact]
    public void Eight_digit_non_date_prefix_stays_a_plain_id()
    {
        using var env = new TestEnv();
        Write(env, "99999999-x.md", Log4brainsAdr);

        Assert.Equal(99999999, Assert.Single(env.Repo.LoadAll()).Id);
    }

    [Fact]
    public void Upgrade_on_write_replaces_the_date_prefixed_file_without_duplicating_it()
    {
        using var env = new TestEnv();
        Write(env, "0001-plain.md", "# Plain\n\n## Status\n\nAccepted\n");
        var path = Write(env, "20240115-use-log4brains.md", Log4brainsAdr);

        env.Authoring.SetStatus("20240115-use-log4brains", "deprecated", previewOnly: false);

        Assert.True(File.Exists(path));
        Assert.Equal(2, Directory.GetFiles(env.Root, "*.md").Length);
        var adr = env.Repo.Find("20240115-use-log4brains")!;
        Assert.Equal(2, adr.Id);
        Assert.Equal(AdrStatus.Deprecated, adr.Status);
        Assert.Equal(3, env.Repo.NextId());
    }

    [Fact]
    public void Frontmatter_date_prefixed_file_ignores_a_pinned_date_id_and_resolves_by_bare_date()
    {
        using var env = new TestEnv();
        Write(env, "0001-plain.md", "# Plain\n\n## Status\n\nAccepted\n");
        Write(env, "20240115-x.md", "---\nid: 20240115\ntitle: X\nstatus: accepted\n---\n\n# X\n");

        Assert.Equal(2, env.Repo.Find("20240115")!.Id);
        Assert.Equal(3, env.Repo.NextId());
    }

    [Fact]
    public void Legacy_supersession_link_to_a_date_prefixed_file_is_remapped()
    {
        using var env = new TestEnv();
        Write(env, "20240115-a.md", Log4brainsAdr.Replace("- Status: accepted", "- Status: superseded by [20240201-b](20240201-b.md)"));
        Write(env, "20240201-b.md", Log4brainsAdr);

        var a = env.Repo.Find("20240115-a")!;
        Assert.Contains(a.Links, l => l.TargetId == env.Repo.Find("20240201-b")!.Id);
    }

    [Fact]
    public void Ids_stay_stable_after_upgrading_a_middle_date_prefixed_file()
    {
        using var env = new TestEnv();
        Write(env, "20240101-a.md", Log4brainsAdr);
        Write(env, "20240201-b.md", Log4brainsAdr);
        Write(env, "20240301-c.md", Log4brainsAdr);
        Assert.Equal([1, 2, 3], new[] { "20240101-a", "20240201-b", "20240301-c" }.Select(n => env.Repo.Find(n)!.Id));

        env.Authoring.SetStatus("20240201-b", "deprecated", previewOnly: false);
        env.Authoring.LinkAdrs("2", "1", "relates-to", bidirectional: false, previewOnly: false);

        Assert.Equal([1, 2, 3], new[] { "20240101-a", "20240201-b", "20240301-c" }.Select(n => env.Repo.Find(n)!.Id));
        Assert.Contains(env.Repo.Find("2")!.Links, l => l.TargetId == 1);
    }

    [Fact]
    public void Date_prefixed_files_are_numbered_after_the_plain_ones()
    {
        using var env = new TestEnv();
        Write(env, "0001-x.md", "# X\n\n## Status\n\nAccepted\n");
        Write(env, "20240101-a.md", Log4brainsAdr);
        Write(env, "20240201-b.md", Log4brainsAdr);

        Assert.Equal(2, env.Repo.Find("20240101-a")!.Id);
        Assert.Equal(3, env.Repo.Find("20240201-b")!.Id);
        Assert.Equal(1, env.Repo.Find("1")!.Id);
    }
}

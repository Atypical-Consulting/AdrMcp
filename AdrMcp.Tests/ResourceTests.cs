using System.Text.Json;
using AdrMcp.Services;
using ModelContextProtocol;

namespace AdrMcp.Tests;

public class ResourceTests
{
    [Fact]
    public void Index_markdown_matches_render_index_output()
    {
        using var env = new TestEnv();
        env.Create("Use PostgreSQL");
        env.Create("Use Kafka");
        env.Utility.RenderIndex(previewOnly: false);
        Assert.Equal(File.ReadAllText(Path.Combine(env.Root, "README.md")), AdrIndexMarkdown.Render(env.Repo.LoadAll()));
        Assert.Equal(env.Resources.Index(), AdrIndexMarkdown.Render(env.Repo.LoadAll()));
    }

    [Fact]
    public void Record_returns_markdown_by_id_and_slug()
    {
        using var env = new TestEnv();
        env.Create("Use PostgreSQL");
        var byId = env.Resources.Record("1");
        Assert.Contains("Use PostgreSQL", byId);
        Assert.Equal(byId, env.Resources.Record(env.Repo.LoadAll()[0].Slug));
    }

    [Fact]
    public void Record_unknown_id_throws()
    {
        using var env = new TestEnv();
        var ex = Assert.Throws<McpException>(() => env.Resources.Record("999"));
        Assert.Contains("999", ex.Message);
    }

    [Fact]
    public void Graph_is_json_with_one_node_per_adr()
    {
        using var env = new TestEnv();
        env.Create("Use PostgreSQL");
        env.Create("Use Kafka");
        using var doc = JsonDocument.Parse(env.Resources.Graph());
        Assert.Equal(2, doc.RootElement.GetProperty("nodes").GetArrayLength());
        Assert.Equal(JsonValueKind.Array, doc.RootElement.GetProperty("edges").ValueKind);
    }

    [Fact]
    public void Index_on_empty_root_is_header_only()
    {
        using var env = new TestEnv();
        Assert.DoesNotContain("0001", env.Resources.Index());
        Assert.Contains("| ID | Title | Status | Date |", env.Resources.Index());
    }

    [Fact]
    public void Scoped_record_resolves_on_multi_root()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "adrmcp-res", Guid.NewGuid().ToString("N"));
        var a = Path.Combine(tmp, "billing", "docs", "adr");
        var b = Path.Combine(tmp, "auth", "docs", "adr");
        var repo = new AdrRepositoryService(AdrOptions.Resolve(["--adr-root", a, "--adr-root", b]));
        var tpl = new AdrTemplateService();
        var auth = new Tools.AuthoringTools(repo, tpl);
        auth.CreateAdr("Billing choice", "c", "d", "e", "madr", null, null, null, false, scope: "billing");
        auth.CreateAdr("Auth choice", "c", "d", "e", "madr", null, null, null, false, scope: "auth");
        var res = new Tools.AdrResources(repo, new AdrGraphService());
        Assert.Contains("Auth choice", res.ScopedRecord("auth", "1"));
        Assert.Contains("billing/0001", res.Index());
        Directory.Delete(tmp, true);
    }
}

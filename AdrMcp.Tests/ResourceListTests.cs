using AdrMcp.Services;
using AdrMcp.Tools;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AdrMcp.Tests;

public class ResourceListTests
{
    [Fact]
    public void Single_root_lists_one_entry_per_adr_ordered_by_id()
    {
        using var env = new TestEnv();
        env.Create("Use PostgreSQL");
        env.Create("Use Kafka");
        var list = AdrResourceCatalog.List(env.Repo);
        Assert.Equal(["adr://records/0001", "adr://records/0002"], list.Select(r => r.Uri));
        Assert.Equal("0001 Use PostgreSQL", list[0].Name);
        Assert.Equal("Use PostgreSQL", list[0].Title);
        Assert.Equal("text/markdown", list[0].MimeType);
        Assert.Contains("proposed", list[0].Description);
        Assert.Matches(@", \d{4}-\d{2}-\d{2}$", list[0].Description);
    }

    [Fact]
    public void Empty_root_lists_nothing()
    {
        using var env = new TestEnv();
        Assert.Empty(AdrResourceCatalog.List(env.Repo));
    }

    [Fact]
    public void Multi_root_lists_scoped_uris_in_config_order_and_each_reads_back()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "adrmcp-res", Guid.NewGuid().ToString("N"));
        var repo = new AdrRepositoryService(AdrOptions.Resolve(
            ["--adr-root", Path.Combine(tmp, "billing", "docs", "adr"), "--adr-root", Path.Combine(tmp, "auth", "docs", "adr")]));
        var auth = new AuthoringTools(repo, new AdrTemplateService());
        auth.CreateAdr("Auth choice", "c", "d", "e", "madr", null, null, null, false, scope: "auth");
        auth.CreateAdr("Billing choice", "c", "d", "e", "madr", null, null, null, false, scope: "billing");
        var res = new AdrResources(repo, new AdrGraphService());

        var list = AdrResourceCatalog.List(repo);
        Assert.Equal(["adr://records/billing/0001", "adr://records/auth/0001"], list.Select(r => r.Uri));
        foreach (var r in list)
        {
            var parts = r.Uri["adr://records/".Length..].Split('/');
            Assert.Contains(r.Title!, res.ScopedRecord(parts[0], parts[1]));
        }
        Directory.Delete(tmp, true);
    }

    [Fact]
    public async Task Resources_list_over_stdio_includes_adrs_statics_and_new_adrs()
    {
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-it", Guid.NewGuid().ToString("N"));
        await using var client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "AdrMcp", Command = "dotnet", Arguments = [McpServerIntegrationTests.ServerDll(), "--adr-root", root]
        }));
        async Task Create(string title) => await client.CallToolAsync("create_adr", new Dictionary<string, object?>
        {
            ["title"] = title, ["context"] = "c", ["decision"] = "d", ["consequences"] = "e", ["previewOnly"] = false
        });

        await Create("Use PostgreSQL");
        Assert.Equal(["adr://graph", "adr://index", "adr://records/0001"], (await client.ListResourcesAsync()).Select(r => r.Uri).Order());

        await Create("Use Kafka"); // no restart
        var listed = await client.ListResourcesAsync();
        Assert.Contains(listed, r => r.Uri == "adr://records/0002");

        foreach (var r in listed.Where(r => r.Uri.StartsWith("adr://records/")))
        {
            var viaList = Assert.IsType<TextResourceContents>((await client.ReadResourceAsync(r.Uri)).Contents[0]);
            var viaTemplate = Assert.IsType<TextResourceContents>((await client.ReadResourceAsync($"adr://records/{int.Parse(r.Uri[^4..])}")).Contents[0]);
            Assert.Equal("text/markdown", viaList.MimeType);
            Assert.Equal(viaTemplate.Text, viaList.Text);
        }
    }
}

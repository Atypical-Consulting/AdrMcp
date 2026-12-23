using System.Text.Json;
using ModelContextProtocol.Client;

namespace AdrMcp.Tests;

/// <summary>
/// End-to-end verification over the real MCP stdio transport: launches the built server
/// as a child process via the SDK client and drives a full ADR workflow.
/// </summary>
public class McpServerIntegrationTests
{
    internal static string ServerDll()
    {
        // The test build copies AdrMcp.dll next to the test assembly (project reference).
        var dir = AppContext.BaseDirectory;
        var dll = Path.Combine(dir, "AdrMcp.dll");
        if (!File.Exists(dll)) throw new FileNotFoundException($"Server dll not found at {dll}");
        return dll;
    }

    private static async Task<McpClient> ConnectAsync(string adrRoot, params string[] extraArgs)
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "AdrMcp",
            Command = "dotnet",
            Arguments = new[] { ServerDll(), "--adr-root", adrRoot }.Concat(extraArgs).ToArray()
        });
        return await McpClient.CreateAsync(transport);
    }

    [Fact]
    public async Task Server_lists_all_tools_over_stdio()
    {
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-it", Guid.NewGuid().ToString("N"));
        await using var client = await ConnectAsync(root);

        var tools = await client.ListToolsAsync();
        var names = tools.Select(t => t.Name).ToHashSet();

        Assert.Contains("create_adr", names);
        Assert.Contains("list_adrs", names);
        Assert.Contains("supersede_adr", names);
        Assert.Contains("validate_adr", names);
        Assert.True(names.Count >= 13, $"Expected all ADR tools, got {names.Count}: {string.Join(", ", names)}");
    }

    [Fact]
    public async Task Prompts_are_listed_and_rendered_over_stdio()
    {
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-it", Guid.NewGuid().ToString("N"));
        await using var client = await ConnectAsync(root);

        var prompts = await client.ListPromptsAsync();
        Assert.Equal(new[] { "adr-author", "adr-review", "adr-supersede" }, prompts.Select(p => p.Name).Order());
        var review = prompts.Single(p => p.Name == "adr-review");
        var arg = Assert.Single(review.ProtocolPrompt.Arguments!, a => a.Name == "idOrSlug");
        Assert.True(arg.Required);

        var result = await client.GetPromptAsync("adr-review", new Dictionary<string, object?> { ["idOrSlug"] = "billing/0007" });
        var message = Assert.Single(result.Messages);
        Assert.Equal(ModelContextProtocol.Protocol.Role.User, message.Role);
        var text = ((ModelContextProtocol.Protocol.TextContentBlock)message.Content).Text;
        Assert.Contains("# Reviewing an ADR", text);
        Assert.Contains("billing/0007", text);
        Assert.False(text.StartsWith("---", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Resources_are_listed_and_readable_over_stdio()
    {
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-it", Guid.NewGuid().ToString("N"));
        await using var client = await ConnectAsync(root);
        await client.CallToolAsync("create_adr", new Dictionary<string, object?>
        {
            ["title"] = "Use PostgreSQL for persistence",
            ["context"] = "c", ["decision"] = "d", ["consequences"] = "e",
            ["previewOnly"] = false
        });

        var templates = await client.ListResourceTemplatesAsync();
        Assert.Contains(templates, t => t.UriTemplate == "adr://records/{id}");
        var resources = await client.ListResourcesAsync();
        Assert.Contains(resources, r => r.Uri == "adr://index");
        Assert.Contains(resources, r => r.Uri == "adr://graph");

        var rec = await client.ReadResourceAsync("adr://records/1");
        var text = Assert.IsType<ModelContextProtocol.Protocol.TextResourceContents>(rec.Contents[0]);
        Assert.Equal("text/markdown", text.MimeType);
        Assert.Contains("Use PostgreSQL for persistence", text.Text);

        var graph = await client.ReadResourceAsync("adr://graph");
        var g = Assert.IsType<ModelContextProtocol.Protocol.TextResourceContents>(graph.Contents[0]);
        using (var doc = JsonDocument.Parse(g.Text))
            Assert.Equal(1, doc.RootElement.GetProperty("nodes").GetArrayLength());

        var err = await Assert.ThrowsAnyAsync<ModelContextProtocol.McpException>(async () => await client.ReadResourceAsync("adr://records/999"));
        Assert.Contains("999", err.Message);
        Assert.NotEmpty(await client.ListResourcesAsync());
    }

    [Fact]
    public async Task Full_workflow_create_list_validate_over_stdio()
    {
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-it", Guid.NewGuid().ToString("N"));
        await using var client = await ConnectAsync(root);

        // create_adr (commit)
        var create = await client.CallToolAsync("create_adr", new Dictionary<string, object?>
        {
            ["title"] = "Use PostgreSQL for persistence",
            ["context"] = "We need a relational store.",
            ["decision"] = "Adopt PostgreSQL.",
            ["consequences"] = "Ops must run Postgres.",
            ["previewOnly"] = false
        });
        Assert.True(create.IsError != true);

        // The file must now exist on disk.
        var file = Path.Combine(root, "0001-use-postgresql-for-persistence.md");
        Assert.True(File.Exists(file), $"Expected ADR file at {file}");

        // list_adrs returns the new ADR.
        var list = await client.CallToolAsync("list_adrs", new Dictionary<string, object?>());
        Assert.True(list.IsError != true);
        Assert.Contains("Use PostgreSQL for persistence", TextOf(list));

        // validate_adr reports no errors.
        var validate = await client.CallToolAsync("validate_adr", new Dictionary<string, object?>());
        Assert.True(validate.IsError != true);
        var validateText = TextOf(validate);
        // The generated ADR is well-formed, so no validation error severity should be present.
        Assert.DoesNotContain("Error", validateText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Roslyn_provider_flags_comment_only_symbol_as_stale_over_stdio()
    {
        using var env = new TestEnv();
        Directory.CreateDirectory(Path.Combine(env.RepoRoot, "src"));
        File.WriteAllText(Path.Combine(env.RepoRoot, "src", "Svc.cs"), "namespace Demo; // Gone used to live here\npublic class Svc { public void Kept() {} }");
        var adr = env.Repo.Find(env.Create("Svc decision").ToString())!;
        adr.CodeRefs.Add(new AdrMcp.Models.CodeRef("src/Svc.cs", "Gone"));
        env.Repo.Save(adr);

        await using (var roslyn = await ConnectAsync(env.Root, "--repo-root", env.RepoRoot, "--code-link-provider", "roslyn"))
            Assert.Contains("Svc decision", TextOf(await roslyn.CallToolAsync("find_stale_adrs", new Dictionary<string, object?>())));

        await using var plain = await ConnectAsync(env.Root, "--repo-root", env.RepoRoot);
        Assert.DoesNotContain("Svc decision", TextOf(await plain.CallToolAsync("find_stale_adrs", new Dictionary<string, object?>())));
    }

    private static string TextOf(ModelContextProtocol.Protocol.CallToolResult result) =>
        string.Concat(result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text));
}

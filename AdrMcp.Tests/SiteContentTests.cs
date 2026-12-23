using System.Buffers.Binary;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using AdrMcp.Services;
using ModelContextProtocol.Server;

namespace AdrMcp.Tests;

/// <summary>
/// Pins the static landing page (site/index.html, site/og.html, site/og.png) to the server's real
/// MCP surface and to the repo, so a shipped tool, prompt or resource cannot go missing from it.
/// </summary>
public class SiteContentTests
{
    private static readonly string Root = RepoRoot();
    private static readonly Lazy<string> RawPage = new(() => Read("site", "index.html"));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AdrMcp.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("AdrMcp.slnx not found above the test binaries.");
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([Root, .. parts])).Replace("\r\n", "\n");

    private static string Page() => RawPage.Value;

    private static string PageText() => WebUtility.HtmlDecode(Page());

    private static IEnumerable<MethodInfo> McpMethods() =>
        typeof(AdrOptions).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly));

    private static IReadOnlyList<string> Names<TAttribute>(Func<TAttribute, string?> pick) where TAttribute : Attribute =>
        McpMethods().Select(m => m.GetCustomAttribute<TAttribute>()).OfType<TAttribute>()
            .Select(a => pick(a) ?? throw new InvalidOperationException($"{typeof(TAttribute).Name} without an explicit name."))
            .Distinct().Order(StringComparer.Ordinal).ToList();

    private static IReadOnlyList<string> ToolNames() => Names<McpServerToolAttribute>(a => a.Name);

    private static IReadOnlyList<string> PromptNames() => Names<McpServerPromptAttribute>(a => a.Name);

    private static IReadOnlyList<string> ResourceUris() => Names<McpServerResourceAttribute>(a => a.UriTemplate);

    private static void AllPresent(string what, IEnumerable<string> expected, string haystack)
    {
        var missing = expected.Where(e => !haystack.Contains(e, StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, $"{what} missing from the page: {string.Join(", ", missing)}");
    }

    [Fact]
    public void In_page_anchors_resolve()
    {
        var ids = Regex.Matches(Page(), "\\bid=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var missing = Regex.Matches(Page(), "href=\"#([^\"]+)\"").Select(m => m.Groups[1].Value)
            .Where(a => !ids.Contains(a)).Distinct().ToList();
        Assert.True(missing.Count == 0, $"href=\"#…\" with no matching id: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Page_is_self_contained()
    {
        Assert.StartsWith("<!doctype html>", Page(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script src=", Page(), StringComparison.OrdinalIgnoreCase);
        var sheets = Regex.Matches(Page(), "<link\\b[^>]*rel=\"stylesheet\"[^>]*>").Select(m => m.Value).ToList();
        Assert.All(sheets, s => Assert.Contains("href=\"https://fonts.googleapis.com/", s));
    }

    [Theory]
    [InlineData("index.html")]
    [InlineData("og.html")]
    public void Container_tags_are_balanced(string file)
    {
        var html = Read("site", file);
        string[] tags = ["section", "div", "pre", "ul", "nav", "main", "header", "footer"];
        var unbalanced = tags
            .Select(t => (Tag: t, Open: Regex.Count(html, $"<{t}[\\s>]"), Close: Regex.Count(html, $"</{t}>")))
            .Where(c => c.Open != c.Close)
            .Select(c => $"{c.Tag} ({c.Open} open, {c.Close} close)").ToList();
        Assert.True(unbalanced.Count == 0, $"{file}: unbalanced {string.Join(", ", unbalanced)}");
    }

    [Fact]
    public void Og_image_is_1200_by_630()
    {
        var png = File.ReadAllBytes(Path.Combine(Root, "site", "og.png"));
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        Assert.Equal(1200, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
        Assert.Equal(630, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
    }

    [Fact]
    public void Strip_tool_count_matches_the_assembly() =>
        Assert.Contains($"<b>{ToolNames().Count}</b> tools", Page());

    [Fact]
    public void Every_mcp_tool_prompt_and_resource_is_named_on_the_page()
    {
        Assert.NotEmpty(ToolNames());
        Assert.NotEmpty(PromptNames());
        Assert.NotEmpty(ResourceUris());
        AllPresent("MCP tools", ToolNames(), PageText());
        AllPresent("MCP prompts", PromptNames(), PageText());
        AllPresent("MCP resource URI templates", ResourceUris(), PageText());
    }

    [Fact]
    public void Protocol_and_transport_are_presented()
    {
        Assert.Contains("id=\"protocol\"", Page());
        AllPresent("transport tokens", ["--transport http", "/mcp", "--http-token", "ADR_TRANSPORT", "resources/list"], PageText());
    }
}

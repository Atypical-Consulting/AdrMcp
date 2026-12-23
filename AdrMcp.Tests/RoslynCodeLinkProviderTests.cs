using AdrMcp.Models;
using AdrMcp.Services;

namespace AdrMcp.Tests;

public sealed class RoslynCodeLinkProviderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "adrmcp-roslyn", Guid.NewGuid().ToString("N"));
    private readonly RoslynCodeLinkProvider _roslyn = new(new FileSystemCodeLinkProvider());

    public RoslynCodeLinkProviderTests()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "Search.cs"), """
            namespace Demo.Services;
            // note: Find a better name
            public class SearchService
            {
                private readonly string _label = "Find";
                public void Search() {}
                public int Count { get; set; }
                public class Inner { public void Run() {} }
            }
            public enum Mode { Fast, Slow }
            public record Hit(string Title, double Score);
            """);
        File.WriteAllText(Path.Combine(_dir, "Repo.cs"), "namespace Demo.Data { public class Repo<T> { public T Get() => default!; } }");
        File.WriteAllText(Path.Combine(_dir, "Empty.cs"), "");
        File.WriteAllText(Path.Combine(_dir, "README.md"), "Foo");
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private bool Resolves(string path, string? symbol = null) => _roslyn.Resolves(new CodeRef(path, symbol), _dir);

    [Theory]
    [InlineData("Search.cs", "Demo.Services.SearchService.Search")]
    [InlineData("Search.cs", "SearchService.Search")]
    [InlineData("Search.cs", "Search")]
    [InlineData("Search.cs", "SearchService.Count")]
    [InlineData("Search.cs", "SearchService._label")]
    [InlineData("Search.cs", "SearchService.Inner.Run")]
    [InlineData("Search.cs", "Demo.Services.Mode.Fast")]
    [InlineData("Search.cs", "Hit.Title")]
    [InlineData("Search.cs", "Search()")]
    [InlineData("Repo.cs", "Demo.Data.Repo<T>.Get")]
    [InlineData("Repo.cs", "Repo.Get")]
    [InlineData("Repo.cs", "global::Demo.Data.Repo<List<int>>.Get")]
    public void Declared_symbols_resolve(string path, string symbol) => Assert.True(Resolves(path, symbol));

    [Theory]
    [InlineData("Search.cs", "Find")]
    [InlineData("Search.cs", "SearchService.Lookup")]
    [InlineData("Search.cs", "Demo.Other.SearchService.Search")]
    [InlineData("Nope.cs", "Search")]
    [InlineData("Empty.cs", "X")]
    public void Undeclared_symbols_do_not_resolve(string path, string symbol) => Assert.False(Resolves(path, symbol));

    [Fact]
    public void Filesystem_provider_is_fooled_by_the_comment()
        => Assert.True(new FileSystemCodeLinkProvider().Resolves(new CodeRef("Search.cs", "Find"), _dir));

    [Fact]
    public void Non_cs_or_symbolless_refs_fall_back()
    {
        Assert.True(Resolves("README.md", "Foo"));
        Assert.True(Resolves("Search.cs"));
        Assert.False(Resolves("Missing.cs"));
        Assert.Equal("roslyn", _roslyn.Name);
    }
}

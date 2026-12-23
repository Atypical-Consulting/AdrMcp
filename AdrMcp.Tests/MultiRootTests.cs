using AdrMcp.Services;

namespace AdrMcp.Tests;

public class MultiRootTests
{
    [Fact]
    public void Repeated_adr_root_yields_named_scopes()
    {
        var o = AdrOptions.Resolve(["--adr-root", "a/billing/docs/adr", "--adr-root=auth=x/y"]);
        Assert.True(o.IsMultiRoot);
        Assert.Equal(["billing", "auth"], o.Roots.Select(r => r.Name));
        Assert.EndsWith(Path.Combine("x", "y"), o.Roots[1].Path);
        Assert.Equal(o.Roots[0].Path, o.Root);
    }

    [Fact]
    public void Leaf_name_is_used_when_path_is_not_docs_adr()
    {
        var o = AdrOptions.Resolve(["--adr-root", "decisions/payments", "--adr-root", "other"]);
        Assert.Equal(["payments", "other"], o.Roots.Select(r => r.Name));
    }

    [Fact]
    public void Duplicate_scope_names_throw() =>
        Assert.Throws<ArgumentException>(() =>
            AdrOptions.Resolve(["--adr-root", "a/billing/docs/adr", "--adr-root", "b/billing/docs/adr"]));

    [Fact]
    public void Single_root_is_unchanged()
    {
        var o = AdrOptions.Resolve(["--adr-root", "custom-adrs"]);
        Assert.False(o.IsMultiRoot);
        Assert.Single(o.Roots);
        Assert.Null(o.Roots[0].Name);
        Assert.EndsWith("custom-adrs", o.Root);
    }

    [Fact]
    public void Adr_root_env_list_is_split()
    {
        var o = AdrOptions.Resolve([], name => name == "ADR_ROOT"
            ? string.Join(Path.PathSeparator, "e/one/docs/adr", "e/two/docs/adr") : null);
        Assert.Equal(["one", "two"], o.Roots.Select(r => r.Name));
    }
}

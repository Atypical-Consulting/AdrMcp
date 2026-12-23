using AdrMcp.Services;

namespace AdrMcp.Tests;

public class TransportOptionsTests
{
    private static string? NoEnv(string _) => null;

    [Fact]
    public void Defaults_are_stdio_on_loopback()
    {
        var o = AdrOptions.Resolve([], NoEnv);
        Assert.Equal("stdio", o.Transport);
        Assert.Equal("http://127.0.0.1:3001", o.HttpUrl);
        Assert.Null(o.HttpToken);
    }

    [Fact]
    public void Cli_flags_set_http_url_and_token()
    {
        var o = AdrOptions.Resolve(["--transport", "HTTP", "--http-url=http://127.0.0.1:5000", "--http-token", "t"], NoEnv);
        Assert.Equal("http", o.Transport);
        Assert.Equal("http://127.0.0.1:5000", o.HttpUrl);
        Assert.Equal("t", o.HttpToken);
    }

    [Fact]
    public void Unknown_transport_throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => AdrOptions.Resolve(["--transport", "carrier-pigeon"], NoEnv));
        Assert.Contains("carrier-pigeon", ex.Message);
    }

    [Fact]
    public void Env_is_used_when_no_flag_and_cli_wins()
    {
        string? Env(string k) => k switch
        {
            "ADR_TRANSPORT" => "http",
            "ADR_HTTP_URL" => "http://127.0.0.1:9",
            "ADR_HTTP_TOKEN" => "e",
            _ => null
        };
        var fromEnv = AdrOptions.Resolve([], Env);
        Assert.Equal("http", fromEnv.Transport);
        Assert.Equal("http://127.0.0.1:9", fromEnv.HttpUrl);
        Assert.Equal("e", fromEnv.HttpToken);
        Assert.Equal("stdio", AdrOptions.Resolve(["--transport", "stdio"], Env).Transport);
    }
}

public class HttpHostTests
{
    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "", true)]
    [InlineData("Bearer s3cret", "s3cret", true)]
    [InlineData(null, "s3cret", false)]
    [InlineData("", "s3cret", false)]
    [InlineData("Bearer nope", "s3cret", false)]
    [InlineData("Basic s3cret", "s3cret", false)]
    public void IsAuthorized_checks_the_bearer_token(string? header, string? token, bool expected) =>
        Assert.Equal(expected, HttpHost.IsAuthorized(header, token));

    [Theory]
    [InlineData("http://127.0.0.1:3001", true)]
    [InlineData("http://localhost:3001", true)]
    [InlineData("http://[::1]:3001", true)]
    [InlineData("http://0.0.0.0:3001", false)]
    [InlineData("not a url", false)]
    public void IsLoopback_classifies_hosts(string url, bool expected) =>
        Assert.Equal(expected, HttpHost.IsLoopback(url));

    [Fact]
    public void Blank_http_token_falls_through_to_env_then_null()
    {
        string? Env(string k) => k == "ADR_HTTP_TOKEN" ? "secret" : null;
        Assert.Equal("secret", AdrOptions.Resolve(["--http-token", ""], Env).HttpToken);
        Assert.Null(AdrOptions.Resolve(["--http-token", ""], _ => null).HttpToken);
        Assert.Null(AdrOptions.Resolve(["--http-token", "  "], k => k == "ADR_HTTP_TOKEN" ? "" : null).HttpToken);
    }

    [Fact]
    public void Transport_validation_can_be_skipped()
    {
        Assert.Equal("stdio", AdrOptions.Resolve(["--transport", "bogus"], _ => null, validateTransport: false).Transport);
    }
}

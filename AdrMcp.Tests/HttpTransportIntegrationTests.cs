using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ModelContextProtocol.Client;

namespace AdrMcp.Tests;

public class HttpTransportIntegrationTests
{
    private sealed class Server(Process process, StringBuilder stderr, string url) : IAsyncDisposable
    {
        public string Url { get; } = url;
        public string Endpoint => Url + "/mcp";

        public string Log
        {
            get { lock (stderr) { return stderr.ToString(); } }
        }

        public ValueTask DisposeAsync()
        {
            try
            { if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException) { }
            process.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private static Task<Server> StartServer(params string[] extra) => StartServer("127.0.0.1", extra);

    private static async Task<Server> StartServer(string bindHost, string[] extra)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string url = $"http://{bindHost}:{port}";

        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[]
                 {
                     McpServerIntegrationTests.ServerDll(), "--adr-root",
                     Path.Combine(Path.GetTempPath(), "adrmcp-http", Guid.NewGuid().ToString("N")),
                     "--transport", "http", "--http-url", url
                 }.Concat(extra))
        {
            psi.ArgumentList.Add(a);
        }

        var process = Process.Start(psi)!;
        var stderr = new StringBuilder();
        process.ErrorDataReceived += (_, e) => { lock (stderr) { stderr.AppendLine(e.Data); } };
        process.OutputDataReceived += (_, e) => { lock (stderr) { stderr.AppendLine(e.Data); } };
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        var server = new Server(process, stderr, url);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            try
            {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(IPAddress.Loopback, port);
                return server;
            }
            catch (SocketException) when (DateTime.UtcNow < deadline && !process.HasExited)
            {
                await Task.Delay(100);
            }
            catch (SocketException)
            {
                await server.DisposeAsync();
                string log;
                lock (stderr)
                {
                    log = stderr.ToString();
                }

                throw new InvalidOperationException("HTTP server did not start: " + log);
            }
        }
    }

    private static Task<McpClient> Connect(Server s, string? bearer = null) =>
        McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(s.Endpoint),
            AdditionalHeaders = bearer is null
                ? null
                : new Dictionary<string, string> { ["Authorization"] = "Bearer " + bearer }
        }));

    [Fact]
    public async Task Http_client_lists_tools()
    {
        await using var server = await StartServer();
        await using var client = await Connect(server);
        var names = (await client.ListToolsAsync()).Select(t => t.Name).ToHashSet();
        Assert.Contains("create_adr", names);
        Assert.Contains("list_adrs", names);
        Assert.NotEmpty(await client.ListResourcesAsync());
        Assert.Contains("adr-review", (await client.ListPromptsAsync()).Select(p => p.Name));
    }

    [Fact]
    public async Task Token_is_required_when_configured()
    {
        await using var server = await StartServer("--http-token", "s3cret");

        using var http = new HttpClient();
        var resp = await http.PostAsync(server.Endpoint, new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);

        await using var client = await Connect(server, "s3cret");
        Assert.Contains("list_adrs", (await client.ListToolsAsync()).Select(t => t.Name));
    }

    [Fact]
    public async Task Cross_site_origin_is_refused()
    {
        await using var server = await StartServer();
        using var http = new HttpClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, server.Endpoint)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        req.Headers.Add("Origin", "http://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task Host_urls_cli_arg_does_not_bind()
    {
        var spare = new TcpListener(IPAddress.Loopback, 0);
        spare.Start();
        int other = ((IPEndPoint)spare.LocalEndpoint).Port;
        spare.Stop();

        await using var server = await StartServer("--urls", $"http://127.0.0.1:{other}");

        using var tcp = new TcpClient();
        await Assert.ThrowsAsync<SocketException>(async () => await tcp.ConnectAsync(IPAddress.Loopback, other));
    }

    [Fact]
    public async Task Non_loopback_bind_without_token_warns_that_empty_counts_as_none()
    {
        await using var server = await StartServer("0.0.0.0", ["--http-token", ""]);

        Assert.Contains("empty token counts as no token", server.Log);
    }

    [Fact]
    public async Task Lint_ignores_an_invalid_transport_env()
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add(McpServerIntegrationTests.ServerDll());
        psi.ArgumentList.Add("lint");
        psi.ArgumentList.Add("--adr-root");
        var root = Path.Combine(Path.GetTempPath(), "adrmcp-lint", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        psi.ArgumentList.Add(root);
        psi.Environment["ADR_TRANSPORT"] = "bogus";

        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();

        string log = await err;
        Assert.DoesNotContain("Unknown transport", log);
        Assert.True(p.ExitCode is 0 or 1, $"exit {p.ExitCode}: {log}");
    }
}

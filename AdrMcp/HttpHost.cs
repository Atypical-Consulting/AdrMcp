using System.Net;
using System.Security.Cryptography;
using System.Text;
using AdrMcp.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AdrMcp;

/// <summary>Streamable HTTP host (<c>--transport http</c>); the endpoint is <c>/mcp</c>.</summary>
public static class HttpHost
{
    /// <summary>True when no token is configured, or the header is exactly <c>Bearer &lt;token&gt;</c>.</summary>
    public static bool IsAuthorized(string? authorizationHeader, string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return true;
        }

        if (authorizationHeader is null)
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes("Bearer " + token);
        var actual = Encoding.UTF8.GetBytes(authorizationHeader);
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    /// <summary>True when the URL's host is <c>localhost</c> or a loopback IP.</summary>
    public static bool IsLoopback(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return uri.IsLoopback
               || (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
    }

    public static async Task RunAsync(string[] args, AdrOptions options)
    {
        var builder = WebApplication.CreateBuilder(); // no CLI args: --urls/--environment must not configure the host

        // stdout is not the protocol here, but keep logs on stderr for parity with stdio mode.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

        builder.Services.AddAdrMcp(options).WithHttpTransport();
        builder.WebHost.UseUrls(options.HttpUrl);

        var app = builder.Build();

        // DNS-rebinding / cross-site defence (MCP Streamable HTTP spec): a browser sends Origin;
        // MCP clients do not. Refuse any non-loopback Origin.
        app.Use(async (ctx, next) =>
        {
            string origin = ctx.Request.Headers.Origin.ToString();
            if (origin.Length > 0 && !IsLoopback(origin))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next();
        });

        if (!string.IsNullOrEmpty(options.HttpToken))
        {
            app.Use(async (ctx, next) =>
            {
                if (!IsAuthorized(ctx.Request.Headers.Authorization.ToString(), options.HttpToken))
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                await next();
            });
        }
        else if (!IsLoopback(options.HttpUrl))
        {
            app.Logger.LogWarning(
                "Listening on {Url} without --http-token (an empty token counts as no token): anyone who can reach it can use the ADR tools.", options.HttpUrl);
        }

        app.MapMcp("/mcp");
        await app.RunAsync();
    }
}

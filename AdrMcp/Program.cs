using AdrMcp;
using AdrMcp.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

bool lint = args.Length > 0 && args[0] == "lint";
var options = AdrOptions.Resolve(args, Environment.GetEnvironmentVariable, validateTransport: !lint);

// Streamable HTTP is opt-in (--transport http); stdio stays the default.
if (!lint && options.Transport == "http")
{
    await HttpHost.RunAsync(args, options);
    return 0;
}

var builder = Host.CreateApplicationBuilder(args);

// stdout is reserved for the MCP protocol; all logs must go to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// Options, domain services and tools: the single registration point for every transport.
var mcp = builder.Services.AddAdrMcp(options);

// `adr-mcp lint` runs the checks and exits; no MCP host.
if (lint)
{
    using var lintHost = builder.Build();
    return LintCommand.Run(lintHost.Services.GetRequiredService<AdrLinter>(),
        lintHost.Services.GetRequiredService<AdrOptions>(), args[1..], Console.Out, Console.Error);
}

mcp.WithStdioServerTransport();
await builder.Build().RunAsync();
return 0;

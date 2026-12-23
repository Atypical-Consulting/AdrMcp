using AdrMcp.Interfaces;
using AdrMcp.Services;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace AdrMcp;

/// <summary>Registrations shared by every transport (stdio, HTTP) and the lint command.</summary>
public static class ServerSetup
{
    /// <summary>
    /// Registers the options, the domain services and the MCP server with its tools. Callers add the
    /// transport. Prompts and resources register here too, so both transports get them.
    /// </summary>
    public static IMcpServerBuilder AddAdrMcp(this IServiceCollection services, AdrOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton<IAdrRepository, AdrRepositoryService>();
        services.AddSingleton<IAdrTemplateService, AdrTemplateService>();
        services.AddSingleton<IAdrValidator, AdrValidationService>();
        services.AddSingleton<IAdrGraphService, AdrGraphService>();
        services.AddSingleton<IEmbeddingProvider, LexicalEmbeddingProvider>();
        services.AddSingleton<ISearchService, SearchService>();
        services.AddSingleton<FileSystemCodeLinkProvider>();
        // Selected by --code-link-provider / ADR_CODE_LINK_PROVIDER; lint and find_stale_adrs both consume it.
        services.AddSingleton<ICodeLinkProvider>(sp => options.CodeLinkProvider == "roslyn"
            ? new RoslynCodeLinkProvider(sp.GetRequiredService<FileSystemCodeLinkProvider>())
            : sp.GetRequiredService<FileSystemCodeLinkProvider>());
        services.AddSingleton<AdrLinter>();

        // Tools, resources and prompts are discovered via [McpServerToolType] / [McpServerResourceType] / [McpServerPromptType] in this assembly.
        return services.AddMcpServer().WithToolsFromAssembly().WithResourcesFromAssembly().WithPromptsFromAssembly()
            // Templates are not listed by resources/list; enumerate every ADR so resource pickers can attach one.
            .WithListResourcesHandler((ctx, _) => ValueTask.FromResult(new ListResourcesResult
            {
                Resources = [.. AdrResourceCatalog.List(ctx.Services!.GetRequiredService<IAdrRepository>())]
            }));
    }
}

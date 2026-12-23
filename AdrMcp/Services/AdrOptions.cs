using System.Text.RegularExpressions;

namespace AdrMcp.Services;

/// <summary>An ADR root directory and its scope name (null when single-root).</summary>
public sealed record AdrRootSpec(string? Name, string Path);

/// <summary>
/// Runtime configuration. <see cref="Root"/> is where ADR files live; <see cref="RepoRoot"/>
/// is the base used to resolve <c>code_refs</c> when checking for stale decisions.
/// </summary>
public sealed record AdrOptions(string Root, string RepoRoot)
{
    /// <summary>One ADR root; <see cref="Name"/> is the scope name (null for a lone root).</summary>
    public IReadOnlyList<AdrRootSpec> Roots { get; init; } = [new AdrRootSpec(null, Root)];

    /// <summary>MCP transport: <c>stdio</c> (default) or <c>http</c> (Streamable HTTP).</summary>
    public string Transport { get; init; } = "stdio";

    /// <summary>Listen URL for the HTTP transport (loopback by default).</summary>
    public string HttpUrl { get; init; } = "http://127.0.0.1:3001";

    /// <summary>Optional bearer token required by the HTTP transport; null means no auth.</summary>
    public string? HttpToken { get; init; }

    /// <summary>Code-link provider for <c>code_refs</c>: <c>filesystem</c> (default) or <c>roslyn</c> (C# declarations).</summary>
    public string CodeLinkProvider { get; init; } = "filesystem";

    /// <summary>True when two or more roots are configured (ADRs then carry a scope).</summary>
    public bool IsMultiRoot => Roots.Count > 1;

    /// <summary>
    /// Resolves options from (in order) every <c>--adr-root</c> arg (<c>name=path</c> or a plain
    /// path, repeatable), the <c>ADR_ROOT</c> env var (a <see cref="Path.PathSeparator"/> list),
    /// then <c>./docs/adr</c> under the current directory. Also reads <c>--transport</c>,
    /// <c>--http-url</c> and <c>--http-token</c> (a blank token counts as unset; env <c>ADR_TRANSPORT</c>, <c>ADR_HTTP_URL</c>,
    /// <c>ADR_HTTP_TOKEN</c>) and <c>--code-link-provider</c> (env <c>ADR_CODE_LINK_PROVIDER</c>);
    /// an unknown transport or code-link provider throws <see cref="ArgumentException"/>.
    /// </summary>
    public static AdrOptions Resolve(string[] args) => Resolve(args, Environment.GetEnvironmentVariable);

    /// <summary>Same as <see cref="Resolve(string[])"/> with an injectable environment reader.</summary>
    public static AdrOptions Resolve(string[] args, Func<string, string?> getEnv)
        => Resolve(args, getEnv, validateTransport: true);

    /// <summary>
    /// Same as above; pass <paramref name="validateTransport"/> false (e.g. for <c>lint</c>, which
    /// ignores the transport) to skip the transport check and fall back to stdio on an unknown value.
    /// </summary>
    public static AdrOptions Resolve(string[] args, Func<string, string?> getEnv, bool validateTransport)
    {
        string repoRoot = ArgValue(args, "--repo-root")
                          ?? getEnv("ADR_REPO_ROOT")
                          ?? Directory.GetCurrentDirectory();

        var entries = ArgValues(args, "--adr-root");
        if (entries.Count == 0)
            entries = (getEnv("ADR_ROOT") ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (entries.Count == 0)
            entries = [Path.Combine(repoRoot, "docs", "adr")];

        var roots = entries.Select(ParseRoot).ToList();
        if (roots.Count > 1)
        {
            var dup = roots.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dup is not null)
                throw new ArgumentException(
                    $"Duplicate ADR scope '{dup.Key}': {string.Join(", ", dup.Select(r => r.Path))}");
        }
        else
            roots[0] = new AdrRootSpec(null, roots[0].Path);

        string transport = (ArgValue(args, "--transport") ?? getEnv("ADR_TRANSPORT") ?? "stdio").ToLowerInvariant();
        if (transport is not ("stdio" or "http"))
        {
            if (!validateTransport) transport = "stdio";
            else throw new ArgumentException($"Unknown transport '{transport}'; expected 'stdio' or 'http'.");
        }

        string codeLinks = (ArgValue(args, "--code-link-provider") ?? getEnv("ADR_CODE_LINK_PROVIDER") ?? "filesystem")
            .Trim().ToLowerInvariant();
        if (codeLinks is not ("filesystem" or "roslyn"))
            throw new ArgumentException($"Unknown code-link provider '{codeLinks}'. Valid values: filesystem, roslyn.");

        return new AdrOptions(roots[0].Path, Path.GetFullPath(repoRoot))
        {
            Roots = roots,
            Transport = transport,
            CodeLinkProvider = codeLinks,
            HttpUrl = ArgValue(args, "--http-url") ?? getEnv("ADR_HTTP_URL") ?? "http://127.0.0.1:3001",
            HttpToken = NullIfBlank(ArgValue(args, "--http-token")) ?? NullIfBlank(getEnv("ADR_HTTP_TOKEN")),
        };
    }

    private static string? NullIfBlank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private static AdrRootSpec ParseRoot(string entry)
    {
        string? name = null;
        string path = entry;
        int eq = entry.IndexOf('=');
        if (eq > 0 && Regex.IsMatch(entry[..eq], "^[A-Za-z0-9][A-Za-z0-9._-]*$"))
        {
            name = entry[..eq];
            path = entry[(eq + 1)..];
        }

        path = Path.GetFullPath(path);
        if (name is null)
        {
            var seg = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
            name = seg.Length == 0 ? "root" : seg.Length >= 3 && seg[^1] == "adr" && seg[^2] == "docs" ? seg[^3] : seg[^1];
        }
        return new AdrRootSpec(name, path);
    }

    private static List<string> ArgValues(string[] args, string name)
    {
        var values = new List<string>();
        string prefix = name + "=";
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                values.Add(args[++i]);
            else if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                values.Add(args[i][prefix.Length..]);
        }
        return values;
    }

    internal static string? ArgValue(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];

        // also support --adr-root=value
        string prefix = name + "=";
        return args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..];
    }
}

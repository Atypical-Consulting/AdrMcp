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

    /// <summary>True when two or more roots are configured (ADRs then carry a scope).</summary>
    public bool IsMultiRoot => Roots.Count > 1;

    /// <summary>
    /// Resolves options from (in order) every <c>--adr-root</c> arg (<c>name=path</c> or a plain
    /// path, repeatable), the <c>ADR_ROOT</c> env var (a <see cref="Path.PathSeparator"/> list),
    /// then <c>./docs/adr</c> under the current directory.
    /// </summary>
    public static AdrOptions Resolve(string[] args) => Resolve(args, Environment.GetEnvironmentVariable);

    /// <summary>Same as <see cref="Resolve(string[])"/> with an injectable environment reader.</summary>
    public static AdrOptions Resolve(string[] args, Func<string, string?> getEnv)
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

        return new AdrOptions(roots[0].Path, Path.GetFullPath(repoRoot)) { Roots = roots };
    }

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

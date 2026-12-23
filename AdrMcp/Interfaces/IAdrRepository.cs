using AdrMcp.Models;

namespace AdrMcp.Interfaces;

/// <summary>Reads and writes ADR markdown files under the configured ADR root.</summary>
public interface IAdrRepository
{
    /// <summary>Absolute path of the ADR root directory (e.g. <c>.../docs/adr</c>).</summary>
    string AdrRoot { get; }

    /// <summary>Loads and parses every ADR in the root (index/README files excluded).</summary>
    IReadOnlyList<Adr> LoadAll(string? scope = null);

    /// <summary>Scope (root) names in configuration order; empty when single-root.</summary>
    IReadOnlyList<string> Scopes { get; }

    /// <summary>The ADR root directory of a scope (single-root: <see cref="AdrRoot"/>).</summary>
    string RootFor(string? scope);

    /// <summary>Finds a single ADR by numeric id, zero-padded id, or slug; on multi-root servers also <c>scope/id</c>. Null if absent.</summary>
    Adr? Find(string idOrSlug);

    /// <summary>The next available sequential id (max existing + 1, or 1 when empty).</summary>
    int NextId(string? scope = null);

    /// <summary>Renders an ADR to its full on-disk markdown (frontmatter + body).</summary>
    string Render(Adr adr);

    /// <summary>Resolves the absolute path an ADR would occupy on disk.</summary>
    string PathFor(Adr adr);

    /// <summary>Persists an ADR to disk (creating the root directory if needed).</summary>
    void Save(Adr adr);

    /// <summary>
    /// Runs a read-modify-write (e.g. <see cref="NextId"/> then <see cref="Save"/>) with all other
    /// exclusive sections blocked, so concurrent HTTP sessions cannot collide. Re-entrant.
    /// </summary>
    T Exclusive<T>(Func<T> body);

    /// <summary>Reads the current on-disk content of an ADR file, or empty if it does not exist.</summary>
    string ReadRaw(Adr adr);
}

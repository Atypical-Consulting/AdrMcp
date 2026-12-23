using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AdrMcp.Interfaces;
using AdrMcp.Models;
using ModelContextProtocol;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace AdrMcp.Services;

/// <summary>Filesystem-backed ADR store: parses/serializes MADR-style markdown + YAML frontmatter.</summary>
public sealed class AdrRepositoryService : IAdrRepository
{
    private static readonly Regex Frontmatter =
        new(@"^﻿?---\s*\r?\n(?<yaml>.*?)\r?\n---\s*\r?\n?(?<body>.*)$",
            RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex LegacyFileName =
        new(@"^(?<id>\d+)-(?<slug>.+)$", RegexOptions.Compiled);

    private static readonly Regex LegacyDateLine =
        new(@"(?m)^[ \t]*Date:[ \t]*(?<date>\d{4}-\d{2}-\d{2})[ \t]*$", RegexOptions.Compiled);

    private static readonly Regex LegacyTitleNumberPrefix =
        new(@"^(?<num>\d+)\.\s*(?<title>.+)$", RegexOptions.Compiled);

    private static readonly Regex LegacyHtmlComment =
        new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

    // Matches a "Superseded by ..." mention anywhere in the Status section (adr-tools keeps
    // the original status word, e.g. "Accepted", as its own line and appends this note on a
    // later line), then pulls the target ADR number out of whatever the link text looks like:
    // "[5]", "[5. Title]", "[ADR-0005]", or "[0005-slug]".
    private static readonly Regex LegacySupersededByNote =
        new(@"superseded\s+by\D*?(?:\[(?:ADR-)?0*(?<num>\d+)|#?(?<num2>\d+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly ISerializer YamlSerializer = new SerializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull | DefaultValuesHandling.OmitEmptyCollections)
        .Build();

    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private readonly AdrOptions _options;

    public AdrRepositoryService(AdrOptions options) => _options = options;

    public string AdrRoot => _options.Root;

    public IReadOnlyList<string> Scopes =>
        _options.IsMultiRoot ? _options.Roots.Select(r => r.Name!).ToList() : [];

    public string RootFor(string? scope)
    {
        if (!_options.IsMultiRoot)
        {
            if (scope is not null) throw new McpException("Scopes require more than one --adr-root.");
            return AdrRoot;
        }
        var spec = _options.Roots.FirstOrDefault(r => string.Equals(r.Name, scope, StringComparison.OrdinalIgnoreCase));
        return spec?.Path ?? throw new McpException(
            $"Unknown scope '{scope}'. Known scopes: {string.Join(", ", Scopes)}.");
    }

    public IReadOnlyList<Adr> LoadAll(string? scope = null)
    {
        var roots = _options.Roots;
        if (scope is not null)
        {
            RootFor(scope); // validates
            roots = roots.Where(r => string.Equals(r.Name, scope, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var adrs = new List<Adr>();
        foreach (var spec in roots)
            foreach (var adr in LoadRoot(spec.Path).OrderBy(a => a.Id))
            {
                adr.Scope = _options.IsMultiRoot ? spec.Name : null;
                adrs.Add(adr);
            }
        return adrs;
    }

    private IEnumerable<Adr> LoadRoot(string root)
    {
        if (!Directory.Exists(root)) return [];

        var adrs = new List<Adr>();
        foreach (var path in Directory.EnumerateFiles(root, "*.md"))
        {
            var name = Path.GetFileName(path);
            if (name.Equals("README.md", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("index.md", StringComparison.OrdinalIgnoreCase))
                continue;

            var adr = TryParse(path);
            if (adr is not null) adrs.Add(adr);
        }

        // Date-prefixed files (log4brains) carry no usable number: number them after the highest
        // non-date-prefixed id, in file-name order (== date order). Positional, so ids stay stable once
        // a write pins one in frontmatter: pinned files keep theirs, the rest skip pinned ids.
        var dated = adrs.Where(a => a.FileNameOverride is not null).OrderBy(a => a.FileNameOverride, StringComparer.Ordinal).ToList();
        var pinned = dated.Where(a => a.Id != 0).Select(a => a.Id).ToHashSet();
        var next = adrs.Where(a => a.FileNameOverride is null).Select(a => a.Id).DefaultIfEmpty(0).Max() + 1;
        foreach (var adr in dated.Where(a => a.Id == 0))
        {
            while (pinned.Contains(next)) next++;
            adr.Id = next++;
        }

        // Legacy "Superseded by [20240120-slug]" notes record the raw date as the target: point it at
        // the date-prefixed file's assigned id when exactly one file carries that date.
        var byDate = adrs.Where(a => a.FileNameOverride is not null)
            .GroupBy(a => a.FileNameOverride![..8]).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Id);
        foreach (var adr in adrs)
            for (var i = 0; i < adr.Links.Count; i++)
                if (adr.Links[i].TargetId >= 10_000_000
                    && byDate.TryGetValue(adr.Links[i].TargetId.ToString(CultureInfo.InvariantCulture), out var target))
                    adr.Links[i] = adr.Links[i] with { TargetId = target };
        return adrs;
    }

    /// <summary>True for <c>YYYYMMDD-...</c> names whose leading 8 digits are a real calendar date.</summary>
    private static bool IsDatePrefixed(string fileNameWithoutExtension) =>
        fileNameWithoutExtension.Length > 8 && fileNameWithoutExtension[8] == '-'
        && DateOnly.TryParseExact(fileNameWithoutExtension[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public Adr? Find(string idOrSlug)
    {
        var all = LoadAll();
        var key = idOrSlug.Trim();

        if (_options.IsMultiRoot)
        {
            int slash = key.IndexOf('/');
            if (slash > 0)
            {
                var scope = key[..slash];
                var inScope = all.Where(a => string.Equals(a.Scope, scope, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inScope.Count > 0) return FindIn(inScope, key[(slash + 1)..]);
            }

            var hits = all.Select(a => (adr: a, one: FindIn([a], key))).Where(t => t.one is not null)
                .Select(t => t.adr).ToList();
            if (hits.Count > 1)
                throw new McpException(
                    $"ADR '{key}' is ambiguous: {string.Join(", ", hits.Select(a => $"{a.Scope}/{a.Id:D4}"))}. Qualify it as scope/id.");
            return hits.FirstOrDefault();
        }

        return FindIn(all, key);
    }

    private static Adr? FindIn(IReadOnlyList<Adr> all, string key)
    {
        if (int.TryParse(key, out var id))
        {
            var byId = all.FirstOrDefault(a => a.Id == id);
            if (byId is not null) return byId;
        }

        var byDate = key.Length == 8 && int.TryParse(key, out _)
            ? all.Where(a => a.FileNameOverride is not null && a.FileNameOverride.StartsWith(key + "-", StringComparison.Ordinal)).ToList()
            : [];
        if (byDate.Count == 1) return byDate[0]; // old addressing by the bare date, when unambiguous

        return all.FirstOrDefault(a => a.Slug.Equals(key, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(a => a.FileName.Equals(key, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(a => Path.GetFileNameWithoutExtension(a.FileName).Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    // ponytail: one process-wide lock across all scopes; per-scope locks if write contention ever matters.
    private readonly object _writeGate = new();

    public T Exclusive<T>(Func<T> body)
    {
        lock (_writeGate) return body();
    }

    public int NextId(string? scope = null)
    {
        if (_options.IsMultiRoot && scope is null)
            throw new McpException($"Specify a scope: {string.Join(", ", Scopes)}.");
        var all = LoadAll(scope);
        return all.Count == 0 ? 1 : all.Max(a => a.Id) + 1;
    }

    public string PathFor(Adr adr) => Path.Combine(RootFor(adr.Scope), adr.FileName);

    public string ReadRaw(Adr adr)
    {
        var path = adr.FilePath ?? PathFor(adr);
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    public void Save(Adr adr)
    {
        Directory.CreateDirectory(RootFor(adr.Scope));
        var path = PathFor(adr);
        File.WriteAllText(path, Render(adr), new UTF8Encoding(false));
        adr.FilePath = path;
    }

    public string Render(Adr adr)
    {
        var dto = new FrontmatterDto
        {
            Id = adr.Id,
            Title = adr.Title,
            Status = EnumMap.ToWire(adr.Status),
            Date = adr.Date == default ? null : adr.Date.ToString("yyyy-MM-dd"),
            Deciders = adr.Deciders.Count > 0 ? adr.Deciders : null,
            Tags = adr.Tags.Count > 0 ? adr.Tags : null,
            Links = adr.Links.Count > 0
                ? adr.Links.Select(l => new LinkDto { Type = EnumMap.ToWire(l.Type), Target = l.TargetId, Scope = l.TargetScope == adr.Scope ? null : l.TargetScope }).ToList()
                : null,
            CodeRefs = adr.CodeRefs.Count > 0
                ? adr.CodeRefs.Select(c => new CodeRefDto { Path = c.Path, Symbol = c.Symbol, Line = c.Line }).ToList()
                : null
        };

        var yaml = YamlSerializer.Serialize(dto).TrimEnd('\r', '\n');
        var body = adr.Body.Replace("\r\n", "\n").TrimEnd() + "\n";
        return $"---\n{yaml}\n---\n\n{body}";
    }

    private Adr? TryParse(string path)
    {
        var text = File.ReadAllText(path);
        var m = Frontmatter.Match(text);
        if (!m.Success) return TryParseLegacyNygard(path, text);

        FrontmatterDto dto;
        try { dto = YamlDeserializer.Deserialize<FrontmatterDto>(m.Groups["yaml"].Value) ?? new FrontmatterDto(); }
        catch { return null; }

        var body = m.Groups["body"].Value.Replace("\r\n", "\n").TrimEnd() + "\n";
        var fileName = Path.GetFileNameWithoutExtension(path);

        int id = dto.Id;
        // An id pinned by the pre-synthetic behaviour (== the date prefix) is a date, not an id.
        if (IsDatePrefixed(fileName) && fileName[..8] == id.ToString(CultureInfo.InvariantCulture)) id = 0;
        string slug = fileName;
        var fnMatch = Regex.Match(fileName, @"^(?<id>\d+)-(?<slug>.+)$");
        var datePrefixed = IsDatePrefixed(fileName);
        if (fnMatch.Success)
        {
            if (id == 0 && !datePrefixed) int.TryParse(fnMatch.Groups["id"].Value, out id);
            slug = fnMatch.Groups["slug"].Value;
        }

        return new Adr
        {
            Id = id,
            FileNameOverride = datePrefixed ? Path.GetFileName(path) : null,
            Slug = slug,
            Title = string.IsNullOrWhiteSpace(dto.Title) ? MarkdownSections.ExtractTitle(body) : dto.Title!,
            Status = EnumMap.ParseStatus(dto.Status),
            Date = DateOnly.TryParse(dto.Date, out var d) ? d : default,
            Deciders = dto.Deciders ?? new(),
            Tags = dto.Tags ?? new(),
            Links = (dto.Links ?? new()).Select(l => new AdrLink(EnumMap.ParseLinkType(l.Type), l.Target, string.IsNullOrWhiteSpace(l.Scope) ? null : l.Scope)).ToList(),
            CodeRefs = (dto.CodeRefs ?? new()).Select(c => new CodeRef(c.Path ?? "", c.Symbol, c.Line)).ToList(),
            Body = body,
            FilePath = path
        };
    }

    /// <summary>
    /// Fallback for classic Nygard-style ADRs (no YAML frontmatter): title/date/status are recovered
    /// from the body text, and log4brains-style metadata bullets (<c>- Status:</c>, <c>- Date:</c>,
    /// <c>- Deciders:</c>, <c>- Tags:</c>) under the title are read too. Only fires for files matching
    /// the conventional NNNN-slug.md naming — anything else (README.md, template.md, unrelated notes)
    /// still returns null, unchanged from prior behavior.
    /// </summary>
    private static Adr? TryParseLegacyNygard(string path, string text)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        var fnMatch = LegacyFileName.Match(fileName);
        if (!fnMatch.Success) return null;
        if (!int.TryParse(fnMatch.Groups["id"].Value, out var id)) return null;

        var datePrefixed = IsDatePrefixed(fileName);
        if (datePrefixed) id = 0; // assigned in LoadRoot

        var body = text.Replace("\r\n", "\n").TrimEnd() + "\n";
        var slug = fnMatch.Groups["slug"].Value;

        var rawTitle = MarkdownSections.ExtractTitle(body);
        var titleMatch = LegacyTitleNumberPrefix.Match(rawTitle);
        var title = titleMatch.Success ? titleMatch.Groups["title"].Value.Trim() : rawTitle;

        var preamble = body.Split("\n##", 2)[0];
        var meta = ReadMetadataBullets(preamble);

        var date = default(DateOnly);
        if (meta.TryGetValue("date", out var dateText)
            && DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var bulletDate))
        {
            date = bulletDate;
        }
        else if (meta.Count > 0
                 && fileName.Length > 8 && fileName[8] == '-'
                 && DateOnly.TryParseExact(fileName[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var nameDate))
        {
            date = nameDate;
        }
        else
        {
            var dateMatch = LegacyDateLine.Match(preamble);
            if (dateMatch.Success && DateOnly.TryParse(dateMatch.Groups["date"].Value, out var d)) date = d;
        }

        var (status, links) = ParseLegacyStatus(
            meta.TryGetValue("status", out var statusText) ? statusText : MarkdownSections.GetSection(body, "Status"));

        return new Adr
        {
            Id = id,
            FileNameOverride = datePrefixed ? Path.GetFileName(path) : null,
            Slug = slug,
            Title = string.IsNullOrWhiteSpace(title) ? slug : title,
            Status = status,
            Date = date,
            Deciders = meta.TryGetValue("deciders", out var deciders)
                ? deciders.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : new(),
            Tags = meta.TryGetValue("tags", out var tags)
                ? tags.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : new(),
            Links = links,
            Body = body,
            FilePath = path
        };
    }

    /// <summary>
    /// Reads log4brains metadata bullets from the first contiguous bullet block under the title
    /// (blank lines before it are allowed); first occurrence of each key wins.
    /// </summary>
    private static Dictionary<string, string> ReadMetadataBullets(string preamble)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var inBlock = false;
        var lines = preamble.Split('\n');
        var titleAt = Array.FindIndex(lines, l => l.StartsWith("# ", StringComparison.Ordinal));
        foreach (var line in lines.Skip(titleAt + 1)) // block starts right after the title
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                if (inBlock) break;
                continue;
            }
            if (!LegacyBullet.IsMatch(line)) break;
            inBlock = true;
            var m = LegacyMetaBullet.Match(line);
            if (!m.Success) continue;
            var key = m.Groups["key"].Value;
            if (result.ContainsKey(key)) continue;
            var value = LegacyHtmlComment.Replace(m.Groups["value"].Value, "").Trim();
            if (value.Length > 0) result[key] = value; // blank bullets fall through to the other sources
        }
        return result;
    }

    /// <summary>Lenient status text for legacy files: strips emphasis/quotes, keeps the first word.</summary>
    private static string NormalizeLegacyStatus(string text)
    {
        return Regex.Match(text, "[A-Za-z]+").Value.ToLowerInvariant(); // first word, decoration ignored
    }

    private static (AdrStatus Status, List<AdrLink> Links) ParseLegacyStatus(string? statusSection)
    {
        if (string.IsNullOrWhiteSpace(statusSection)) return (AdrStatus.Proposed, new());

        var cleaned = LegacyHtmlComment.Replace(statusSection, "").Trim();
        var lines = cleaned
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var firstLine = lines.FirstOrDefault() ?? "";

        foreach (var line in lines)
        {
            var supersededMatch = LegacySupersededByNote.Match(line);
            if (!supersededMatch.Success) continue;

            var targetText = supersededMatch.Groups["num"].Success
                ? supersededMatch.Groups["num"].Value
                : supersededMatch.Groups["num2"].Value;
            var links = int.TryParse(targetText, out var target)
                ? new List<AdrLink> { new AdrLink(AdrLinkType.SupersededBy, target) }
                : new List<AdrLink>();
            return (AdrStatus.Superseded, links);
        }

        return (EnumMap.ParseStatus(NormalizeLegacyStatus(firstLine)), new());
    }

    // ---- YAML DTOs (UnderscoredNamingConvention maps CodeRefs -> code_refs, etc.) ----

    private sealed class FrontmatterDto
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? Status { get; set; }
        public string? Date { get; set; }
        public List<string>? Deciders { get; set; }
        public List<string>? Tags { get; set; }
        public List<LinkDto>? Links { get; set; }
        public List<CodeRefDto>? CodeRefs { get; set; }
    }

    private sealed class LinkDto
    {
        public string? Type { get; set; }
        public int Target { get; set; }
        public string? Scope { get; set; }
    }

    private sealed class CodeRefDto
    {
        public string? Path { get; set; }
        public string? Symbol { get; set; }
        public int? Line { get; set; }
    }

    private static readonly Regex LegacyBullet = new(@"^[ \t]*[-*][ \t]+", RegexOptions.Compiled);

    private static readonly Regex LegacyMetaBullet =
            new(@"(?im)^[ \t]*[-*][ \t]+(?<key>Status|Date|Deciders|Tags)[ \t]*:[ \t]*(?<value>.*?)[ \t]*$",
                RegexOptions.Compiled);
}

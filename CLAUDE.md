# CLAUDE.md

Guidance for Claude Code (and other agents) working in this repository.

## What this project is

AdrMcp is an **MCP server for Architectural Decision Records (ADRs)**. It lets
an agent navigate, author, validate, link, and analyze decision records stored
as Markdown files on disk. It targets **.NET 11**, communicates over
**stdio** by default (Streamable HTTP opt-in via `--transport http`) using the **ModelContextProtocol** SDK, and exposes 18
tools. All mutating tools are **preview-by-default**.

## Architecture

The code is layered: **Tools → Services → Models / Interfaces**, wired together
with dependency injection in `AdrMcp/Program.cs`, which resolves options and runs the
stdio MCP host (or `HttpHost.RunAsync` for `--transport http`). Shared registrations
(options, services, tools — and any prompts/resources) live in `ServerSetup.AddAdrMcp`,
used by both transports.

- **`AdrMcp/Prompts/`** — `AdrPrompts`: the three skills served as MCP prompts, embedded from
  `.claude/skills/*/SKILL.md` (single source; `PromptTests` fails on drift).
- **`AdrMcp/Tools/`** — MCP tool surface, grouped by concern:
  - `NavigationTools` — `list_adrs`, `get_adr`, `search_adrs`, `get_adr_index`,
    `find_related_adrs`, `get_adr_graph`
  - `AuthoringTools` — `create_adr`, `update_adr`, `set_status`,
    `supersede_adr`, `link_adrs`, `validate_adr`
  - `IntelligenceTools` — `detect_conflicts`, `find_stale_adrs`,
    `coverage_report`, `suggest_adr_from_change`
  - `UtilityTools` — `render_index`, `diff_adr`
  - `AdrResources` — read-only MCP resources: `adr://records/{id}`, `adr://records/{scope}/{id}`,
    `adr://index`, `adr://graph`; `resources/list` also enumerates every ADR via
    `Services/AdrResourceCatalog` (registered with `WithListResourcesHandler` in `ServerSetup`)
  Tool methods are annotated with `[McpServerTool]`; every parameter carries a
  `[Description]`.
- **`AdrMcp/LintCommand.cs`** — `adr-mcp lint` CLI. `Program.cs` dispatches a leading `lint`
  arg to it (no MCP host), backed by `Services/AdrLinter` + `LintFormatter`; the stdio MCP
  server stays the default when there is no subcommand.
- **`AdrMcp/Services/`** — business logic: `AdrLinter`, `AdrRepositoryService`,
  `AdrValidationService`, `AdrGraphService`, `AdrTemplateService`,
  `AdrLifecycle`, `SearchService`, `FileSystemCodeLinkProvider`,
  `RoslynCodeLinkProvider`, `LexicalEmbeddingProvider`, plus helpers (`DiffUtil`, `MarkdownSections`,
  `Slug`, `Map`, `EnumMap`, `Authoring`) and `AdrOptions` for configuration.
- **`AdrMcp/Interfaces/`** — abstractions the services implement and depend on:
  `IAdrRepository`, `IAdrValidator`, `IAdrGraphService`, `IAdrTemplateService`,
  `ISearchService`, `ICodeLinkProvider`, `IEmbeddingProvider`.
- **`AdrMcp.Tests/`** — xUnit test project mirroring the source layout.

## Storage format

The repo's own ADRs (`docs/adr/`, 0000-0010, plus portfolio decisions
copied verbatim under their portfolio number and tagged `subject:*`, e.g. 0031) are guarded by `AdrMcp.Tests/RepoAdrCorpusTests.cs`: a rename
that breaks a `code_refs` symbol, a one-sided link, or a new ADR without an index row fails the suite.
Update the ADR in the same PR.

ADRs are Markdown files under **`docs/adr/`**, one file per decision, numbered
and slugged (e.g. `0000-record-architecture-decisions.md`). The default
authoring format is **MADR 4.0**; a **Nygard** and a **Y-statement** template are also supported. An
index can be regenerated with `render_index`.

**Scopes.** Several roots can be served at once (repeated `--adr-root`, or an
`ADR_ROOT` list); each is a *scope* with its own numbering, and ADRs are
addressed as `scope/id`. `AdrRepositoryService` owns scope parsing (`Find`,
`LoadAll(scope)`, `NextId(scope)`, `RootFor`); `Adr.Scope` is null when there is
only one root, so single-root output is unchanged.

**Reading legacy corpora.** `AdrRepositoryService` also reads classic
Nygard-format files that have no YAML frontmatter at all — the original
Nygard/adr-tools convention (title/date/status/context/decision/consequences,
nothing else). This only kicks in for files matching the `NNNN-slug.md`
naming; title/date/status are recovered from the body (a `Date: YYYY-MM-DD`
line, the `## Status` section — including a `Superseded by [NNNN](...)` line,
which also records the structured supersession link). The first mutating tool
call against such a file upgrades it to the frontmatter format on save, since
writes are preview-by-default and the added frontmatter is a visible diff
before it's applied.

log4brains-style files (metadata in `- Status:` / `- Date:` / `- Deciders:` /
`- Tags:` bullets under the title, `YYYYMMDD-slug.md` names) are read the same
way, the filename date backing a missing `Date` bullet, and are upgraded to
frontmatter on the first write.

## Conventions

- **Preview-by-default writes.** Any tool that creates or changes files
  (`create_adr`, `update_adr`, `set_status`, `supersede_adr`, `link_adrs`,
  `render_index`) returns a preview of the intended change and only applies it
  when the caller explicitly confirms. Preserve this behavior when adding or
  modifying tools.
- **Lifecycle.** Status transitions (proposed → accepted / rejected →
  deprecated / superseded) are enforced through `AdrLifecycle`. Supersession
  and linking maintain bidirectional links between records.
- **Provider-based code linking.** Associating ADRs with source code and
  detecting stale decisions goes through `ICodeLinkProvider` (default:
  `FileSystemCodeLinkProvider`; `--code-link-provider roslyn` selects
  `RoslynCodeLinkProvider`, a syntax-tree-only C# declaration matcher, chosen in
  `ServerSetup.AddAdrMcp` and honoured by `adr-mcp lint` too). Intelligence tools (`find_stale_adrs`,
  `coverage_report`, `suggest_adr_from_change`, `detect_conflicts`) build on
  this abstraction — keep the provider seam intact rather than reaching into
  the filesystem directly from tools.
- **Serialized writes.** Mutating tools run inside `IAdrRepository.Exclusive(...)` (one
  process-wide lock in `AdrRepositoryService`) so `NextId` + `Save` is atomic across HTTP sessions.
  New mutating tools must do the same.
- **Search.** `SearchService` combines lexical matching with semantic
  (embedding-based) search via `IEmbeddingProvider`.
- **Landing page.** `site/index.html` is pinned by `AdrMcp.Tests/SiteContentTests.cs`:
  a new `[McpServerTool]`, `[McpServerPrompt]` or `[McpServerResource]` fails CI until
  the page names it, and the strip's tool count must match the assembly.

## Skills

Three Claude skills live in `.claude/skills/`:

- `adr-author` — guided authoring of a new decision record
- `adr-review` — reviewing/critiquing an existing ADR
- `adr-supersede` — driving the supersession lifecycle and bidirectional links

Editing a `SKILL.md` changes the served MCP prompt too; a new `adr-*` skill needs a csproj
`EmbeddedResource` and an `AdrPrompts` method.

## Build and test

The solution uses the new XML solution format, `AdrMcp.slnx`.

```bash
dotnet build AdrMcp.slnx
dotnet test AdrMcp.slnx
dotnet run build.cs -- coverage   # what CI runs on ubuntu (needs the .NET 11 SDK)
```

CI runs `build.cs` (an Isotope build; targets `restore`, `compile`, `test`, `coverage`, plus the
release targets `stamp`, `pack`, `verify-pack`, `mcpb` described in PUBLISH.md) and
gates merges at **80% line coverage**. Keep new code covered. CI's `adr-lint` job also runs the root
`action.yml` (composite Action wrapping `adr-mcp lint`) against `docs/adr` and asserts that
`.github/adr-lint-fixture` fails it.

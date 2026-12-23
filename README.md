![AdrMcp banner](.github/banner.png)

# AdrMcp

<!-- portfolio-toc:start -->

## Table of Contents

- [Features](#features)
- [The problem](#the-problem)
- [The solution](#the-solution)
- [Storage & format](#storage--format)
- [Tools](#tools)
- [Configuration](#configuration)
- [Run](#run)
- [Usage](#usage)
- [Claude skills](#claude-skills)
- [Develop](#develop)
- [Continuous integration](#continuous-integration)
- [Project layout](#project-layout)
- [Tech Stack](#tech-stack)
- [Roadmap](#roadmap)
- [Contributing](#contributing)

<!-- portfolio-toc:end -->

<!-- portfolio-getstarted:start -->

## Getting Started

### Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download)

### Run

```bash
git clone https://github.com/Atypical-Consulting/AdrMcp.git
cd AdrMcp
dotnet restore
dotnet build
dotnet run --project AdrMcp/AdrMcp.csproj
```

<!-- portfolio-getstarted:end -->



<!-- mcp-name: io.github.Atypical-Consulting/adr-mcp -->

**Every architectural decision, on the record** — an MCP server that turns a folder of Markdown
ADRs into live tools your AI agent can use: search, author, validate, link, and trace decisions.

[![CI](https://github.com/Atypical-Consulting/AdrMcp/actions/workflows/ci.yml/badge.svg)](https://github.com/Atypical-Consulting/AdrMcp/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/AdrMcp.svg)](https://www.nuget.org/packages/AdrMcp)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)
![MCP server](https://img.shields.io/badge/MCP-server-f4b942)

🌐 **[atypical-consulting.github.io/AdrMcp](https://atypical-consulting.github.io/AdrMcp/)**

![AdrMcp — Every architectural decision, on the record](https://atypical-consulting.github.io/AdrMcp/og.png)

## Features

- **CI lint** — `adr-mcp lint` validates every ADR, its links and `code_refs` without an MCP client; `--format text|json|github`, non-zero exit on errors.
- **Read & search ADRs** — `list_adrs`, `get_adr`, `search_adrs` (lexical or semantic), and `get_adr_index` for the full decision timeline.
- **Author from a template** — `create_adr` drafts MADR-, Nygard- or Y-statement-format ADRs; `update_adr` replaces or appends a single section.
- **Lifecycle-aware transitions** — `set_status` enforces the ADR lifecycle; `supersede_adr` creates the replacement and marks/links the old one superseded in a single call.
- **MCP resources** — ADRs, the index and the graph are also readable as `adr://` resources.
- **Relationship graph & staleness detection** — `find_related_adrs` / `get_adr_graph` expose links and supersession chains; `find_stale_adrs` flags ADRs whose `code_refs` no longer resolve in the codebase.
- **Conflict & coverage analysis** — `detect_conflicts` surfaces contradictory accepted decisions; `coverage_report` highlights ADR coverage gaps by architectural area.
- **Preview-by-default writes** — every mutating tool defaults to `previewOnly: true` and returns a unified diff before anything touches disk.
- **Stdio or HTTP** — stdio by default; opt in to MCP Streamable HTTP with `--transport http` (loopback by default, optional bearer token).
- **Skills as MCP prompts** — the same three workflows are served via `prompts/list` / `prompts/get` for clients that are not Claude Code.
- **Ships as a dotnet tool, NuGet package, and Docker image**, plus three bundled Claude Code skills (`adr-author`, `adr-review`, `adr-supersede`) for the judgment layer on top of the raw tools.

## The problem

Architectural decisions get made in Slack threads, PR comments, and someone's head — then the
reasoning evaporates. Months later a teammate asks "why is it done this way?", nobody remembers, and
the decision gets silently re-litigated or accidentally reversed. ADRs fix that — *if* they're
written and kept honest. But a folder of Markdown files is inert: you can't ask it what's still
`accepted`, trace what superseded what, or notice a decision that no longer matches the code.

It's worse with AI coding agents: the one collaborator that could keep decisions current has no way
to read, write, or reason about them.

## The solution

AdrMcp makes that folder a live surface any MCP client can work. It gives your agent tools to list
and search decisions, draft new ones from a [MADR](https://adr.github.io/madr/) template, validate
structure and links, **supersede** a decision while preserving its history, and flag stale or
conflicting ones — all **preview-by-default**, so nothing is written without you seeing the diff.

The records stay plain Markdown in git; AdrMcp adds the tools. Built as a .NET 11 stdio MCP server,
architecturally modeled on [RoselineMCP](https://github.com/Atypical-Consulting/RoselineMCP) —
layered `Tools → Services`, `[McpServerTool]` attributes, shipped as a `dotnet tool` + Docker image.

## Storage & format

AdrMcp records its own architecture decisions this way, see [`docs/adr/`](docs/adr/README.md).

ADRs are markdown files under an ADR root (default `docs/adr/`), one file per decision named
`NNNN-kebab-title.md`, using **MADR 4.0** frontmatter + sections:

```markdown
---
id: 1
title: Use PostgreSQL for persistence
status: accepted          # proposed | accepted | rejected | deprecated | superseded
date: 2026-07-08
tags: [data]
links:
  - { type: superseded-by, target: 5 }
  - { type: relates-to, target: 3, scope: auth }   # cross-scope link (multi-root servers only)
code_refs:
  - { path: src/Data/Repository.cs, symbol: PostgresRepository }
---

# Use PostgreSQL for persistence

## Context and Problem Statement
...
## Decision Outcome
...
## Consequences
...
```

Everything is git-native, human-readable, and diff-able — no database.

### Importing existing corpora

Existing adr-tools/Nygard files and log4brains files (metadata in `- Status:` / `- Date:` /
`- Deciders:` / `- Tags:` bullets under the title) are readable without conversion. They are
upgraded to frontmatter on the first write (preview first, same path, body preserved).

Date-prefixed log4brains files (`20240115-slug.md`) get synthetic ids numbered after the highest
plain id, in file-name order, so same-day files never collide and `NextId()` stays small. Address
them by file name, stem (`20240115-slug`) or slug; the ids can shift when an earlier-dated file is
added, so link them by file name until upgraded. New ADRs keep the `NNNN-slug.md` format.

## Tools

| Tool | Kind | Description |
| --- | --- | --- |
| `list_adrs` | read | List/filter ADRs (status, tag, date range, `scope`) |
| `get_adr` | read | Get one ADR; optionally only selected `##` sections |
| `search_adrs` | read | Lexical (default) or `semantic` term-vector search; optional `scope` |
| `get_adr_index` | read | The decision log / timeline; optional `scope` |
| `find_related_adrs` | read | Incoming/outgoing links (including from other scopes) + supersession chain; accepts `scope/id` |
| `get_adr_graph` | read | Full relationship graph (nodes + typed edges); optional `scope` |
| `create_adr` | write | Create an ADR from a template (`madr`, `nygard` or `y-statement`); `scope` on multi-root servers |
| `update_adr` | write | Replace/append a single `##` section |
| `set_status` | write | Transition status (enforces the lifecycle) |
| `supersede_adr` | write | Create replacement + mark old superseded + link, in one call |
| `link_adrs` | write | Typed link between two ADRs (adds inverse); across scopes as `billing/0001` -> `auth/0003` |
| `validate_adr` | read | MADR compliance: sections, status, dangling links, duplicate ids |
| `detect_conflicts` | read | Explicit `conflicts-with` + highly similar accepted ADRs |
| `find_stale_adrs` | read | ADRs whose `code_refs` no longer resolve |
| `coverage_report` | read | ADR coverage per architectural area (tag); surfaces gaps |
| `suggest_adr_from_change` | read | Draft an ADR proposal from a unified diff |
| `render_index` | write | Regenerate the browsable `README.md` decision index (one per root on multi-root servers; optional `scope`) |
| `diff_adr` | read | Diff two ADRs, or a file vs its canonical rendering |

**Writes are preview-by-default.** Every mutating tool takes `previewOnly` (default `true`) and
returns a unified diff of the intended change; pass `previewOnly=false` to write to disk.

### Resources

Read-only MCP resources, for clients that attach context (resource pickers) without calling a tool.

| URI | MIME | Content |
| --- | --- | --- |
| `adr://records/{id}` | `text/markdown` | One ADR's Markdown, by id or slug |
| `adr://records/{scope}/{id}` | `text/markdown` | Same, on multi-root servers (e.g. `adr://records/billing/0007`) |
| `adr://index` | `text/markdown` | The decision index table `render_index` writes |
| `adr://graph` | `application/json` | The relationship graph (as `get_adr_graph`) |

`resources/list` also enumerates every ADR as a concrete resource (`adr://records/0007`, or `adr://records/billing/0007` on multi-root servers), read live from disk on each call, so pickers can attach any record. Nothing notifies clients of changes; they re-list to see new ADRs.

## Configuration

Resolved in order: CLI arg → env var → default.

| Setting | CLI | Env | Default |
| --- | --- | --- | --- |
| ADR root | `--adr-root <path>` (repeatable; `name=path`) | `ADR_ROOT` (list separated by `:` on Unix, `;` on Windows) | `<repo>/docs/adr` |
| Repo root (for `code_refs`) | `--repo-root <path>` | `ADR_REPO_ROOT` | current directory |
| Transport | `--transport stdio\|http` | `ADR_TRANSPORT` | `stdio` |
| HTTP listen URL | `--http-url <url>` | `ADR_HTTP_URL` | `http://127.0.0.1:3001` |
| HTTP bearer token | `--http-token <secret>` | `ADR_HTTP_TOKEN` | none (no auth) |
| Code-link provider | `--code-link-provider <filesystem\|roslyn>` | `ADR_CODE_LINK_PROVIDER` | `filesystem` |

### Multiple ADR roots (monorepos)

Repeat `--adr-root` (or list several paths in `ADR_ROOT`) to serve one root per **scope**:

```json
"args": ["--adr-root", "services/billing/docs/adr", "--adr-root", "auth=services/identity/docs/adr"]
```

A scope name is explicit (`name=path`) or derived: `services/billing/docs/adr` becomes `billing`,
any other path uses its last segment. Duplicate names are rejected. Each root is numbered
independently, ADRs are addressed as `scope/id` (e.g. `billing/0007`; a bare id matching several
scopes is an error), `list_adrs`, `search_adrs`, `get_adr_index` and `get_adr_graph` take a `scope` filter, `find_related_adrs` follows links across scopes, `render_index` writes one `README.md` per root, and `create_adr` requires `scope`.
`link_adrs billing/0001 auth/0003` links ADRs across scopes, writing both directions (`scope:` is stored only on cross-scope links and omitted for same-scope ones). `find_stale_adrs`, `detect_conflicts` and `coverage_report` take a `scope` filter too, and `coverage_report` lists scope-qualified `adrRefs`. With a single root nothing changes.

### Code-linking is provider-based

`find_stale_adrs` resolves `code_refs` through an `ICodeLinkProvider`. The default
`FileSystemCodeLinkProvider` is language-agnostic (a ref resolves if the file exists and, when a
symbol is given, that symbol's text is present) — so a renamed symbol still "resolves" if its old name
survives in a comment or string.

`--code-link-provider roslyn` selects `RoslynCodeLinkProvider`, which parses a `.cs` file with
`Microsoft.CodeAnalysis.CSharp` and resolves the symbol against the file's *declarations* (namespaces,
types, members): a fully-qualified name or any dotted suffix of it (`Ns.Type.Member`, `Type.Member`,
`Member`) is live, a comment or call site is not. Non-`.cs` refs and refs without a symbol fall back to
the file-system provider. It reads syntax only — no MSBuild, SDK or restore needed, so it works in the
Docker image and under `dnx` — which means the ref must point at the file that declares the symbol (no
partial types across files, inherited or extension members, or `using` aliases; declarations inside inactive `#if` branches are not seen). `adr-mcp lint` uses the
same provider. Other providers (e.g. codebase-memory) can be plugged in behind the same interface.

## Run

```bash
# from source
dotnet run --project AdrMcp -- --adr-root ./docs/adr

# as a global tool
dotnet tool install -g AdrMcp
adr-mcp --adr-root ./docs/adr
```

### Lint (CI)

```bash
adr-mcp lint [--adr-root <path>] [--repo-root <path>] [--format text|json|github]
```

Runs every ADR check without starting the MCP server; with no subcommand `adr-mcp` serves MCP as before.

| Check | Finds | Severity |
| --- | --- | --- |
| `validate` | missing sections/title/date, duplicate ids, dangling links, superseded without `superseded-by` | as reported by the validator |
| `one-sided-link` | a link with no inverse link on its target | warning |
| `stale-code-ref` | a `code_refs` entry (non-rejected ADR) that no longer resolves | error |

Formats: `text` (default), `json` (`errors`, `warnings`, `findings`), `github` (workflow-command annotations for Actions).

Exit codes: `0` no errors, `1` at least one error finding, `2` unknown `--format` or ADR root not found.

### Lint in GitHub Actions

The repo root is a composite Action wrapping `adr-mcp lint` (annotated findings, job fails on errors):

```yaml
- uses: actions/checkout@v7
- uses: Atypical-Consulting/AdrMcp@v<next>   # a release that contains `adr-mcp lint`
  with:
    adr-root: docs/adr
```

| Input | Default | Meaning |
| --- | --- | --- |
| `adr-root` | `docs/adr` | ADR folder, relative to the workspace |
| `repo-root` | `.` | Base for resolving `code_refs` |
| `format` | `github` | `text`, `json` or `github` |
| `version` | latest | AdrMcp tool version to install |
| `source` | none | Extra NuGet source (folder or URL) to install from |
| `dotnet-version` | `11.0.x` | SDK for `actions/setup-dotnet` |

The default (latest) `version` only works from the first published AdrMcp release that includes `adr-mcp lint`.

### MCP client config

```json
{
  "mcpServers": {
    "adr": {
      "command": "adr-mcp",
      "args": ["--adr-root", "/path/to/repo/docs/adr", "--repo-root", "/path/to/repo"]
    }
  }
}
```

### HTTP transport

```bash
adr-mcp --transport http --http-token "$ADR_HTTP_TOKEN"   # serves http://127.0.0.1:3001/mcp
```

Client config (e.g. Claude Code `--transport http`, VS Code):

```json
{
  "mcpServers": {
    "adr": {
      "type": "http",
      "url": "http://127.0.0.1:3001/mcp",
      "headers": { "Authorization": "Bearer <token>" }
    }
  }
}
```

**Security.** The server binds loopback by default; binding elsewhere without a token logs a
warning. Set `--http-token` before listening beyond localhost: write tools stay preview-by-default,
but anyone holding the token can pass `previewOnly=false`. There is no TLS; terminate it in a
reverse proxy.

An empty or whitespace `--http-token` / `ADR_HTTP_TOKEN` counts as unset: that source is skipped and
the next one is used (so `--http-token ""` with `ADR_HTTP_TOKEN=secret` authenticates with `secret`);
with no token left there is no auth, and a non-loopback bind logs the warning above. Only the
`--http-url` option sets the listen address: other CLI args such as `--urls` or `--environment` do
not configure the HTTP host. Mutating tool calls are serialized within the process, so concurrent
sessions cannot be handed the same ADR id; there is no cross-process locking.

### Docker

```bash
docker build -t adr-mcp .
docker run --rm -i -v "$PWD:/workspace" adr-mcp --adr-root /workspace/docs/adr
```

HTTP mode (publish on loopback only):

```bash
docker run --rm -p 127.0.0.1:3001:3001 -v "$PWD:/workspace" \
  -e ADR_TRANSPORT=http -e ADR_HTTP_URL=http://0.0.0.0:3001 -e ADR_HTTP_TOKEN=change-me adr-mcp
```

## Usage

Once `adr-mcp` is registered as an MCP server, an agent calls its tools directly. A typical
read-then-write flow:

```jsonc
// "What ADRs do we have about data storage?"
list_adrs({ "tag": "data" })
// → [{ "id": 5, "title": "Use PostgreSQL for persistence", "status": "accepted", "tags": ["data"] }]

// "Draft a decision for switching to gRPC internally" — nothing is written yet
create_adr({
  "title": "Adopt gRPC for internal services",
  "template": "madr",
  "previewOnly": true
})
// → unified diff of the new docs/adr/0006-adopt-grpc-for-internal-services.md

// Once the content looks right, write it for real
create_adr({ "title": "Adopt gRPC for internal services", "template": "madr", "previewOnly": false })

// Later, retire an old decision in favor of a new one, preserving history
supersede_adr({ "oldId": 2, "newTitle": "Replace REST gateway with gRPC", "previewOnly": false })
```

## Claude skills

Three project skills under `.claude/skills/` add the judgment/workflow layer on top of the
MCP tools (the server provides the mechanics; the skills provide the craft). They activate
automatically in Claude Code when the connected AdrMcp server is available:

| Skill | Triggers on | What it does |
| --- | --- | --- |
| `adr-author` | "write an ADR", "record this decision" | Decide if a decision warrants an ADR, frame a sharp Context/Decision/Consequences, draft via `create_adr` + `validate_adr` |
| `adr-review` | "review this ADR", "does this decision hold up" | Structural + substantive critique against a rubric, using `validate_adr` / `detect_conflicts` |
| `adr-supersede` | "we changed our mind", "retire this decision" | Pick the right lifecycle move and drive `supersede_adr` / `set_status` with correct linking |

**Also served as MCP prompts.** Every other client (Claude Desktop, VS Code, Cursor, custom agents)
gets the same workflows through `prompts/list` / `prompts/get`, generated from the very same
`SKILL.md` files (embedded at build time, frontmatter stripped):

| Prompt | Arguments |
| --- | --- |
| `adr-author` | `title` (optional), `context` (optional) |
| `adr-review` | `idOrSlug` (required; `scope/id` on multi-root servers) |
| `adr-supersede` | `idOrSlug` (required; `scope/id` on multi-root servers), `newTitle` (optional) |

## Develop

```bash
dotnet build AdrMcp.slnx
dotnet test AdrMcp.slnx        # unit tests + MCP-over-stdio integration tests
dotnet pack AdrMcp/AdrMcp.csproj -c Release -o ./artifacts
```

CI builds with [`build.cs`](build.cs), an [Isotope](https://github.com/Atypical-Consulting/Isotope)
build (needs the .NET 11 SDK). `dotnet run build.cs` lists its targets; `dotnet run build.cs -- coverage`
runs the ubuntu leg locally, 80% coverage gate included. See [CONTRIBUTING.md](CONTRIBUTING.md#run-the-ci-build-locally).

## Continuous integration

CI/CD runs on GitHub Actions, modeled on [RoselineMCP](https://github.com/Atypical-Consulting/RoselineMCP):

| Workflow | Trigger | What it does |
| --- | --- | --- |
| `ci.yml` | push / PR to `main`/`dev` | `dotnet run build.cs` matrix (ubuntu/windows/macos); 80% line-coverage gate on ubuntu |
| `ci.yml` (`adr-lint` job) | push / PR to `main`/`dev` | Runs the root `action.yml` against `docs/adr` with the tool packed from the commit, and asserts a broken fixture fails |
| `codeql.yml` | push / PR / weekly | CodeQL security analysis (C#) |
| `pages.yml` | push to `site/**` on `dev` | Publish the landing page to GitHub Pages |
| `release-please.yml` | push to `dev` | Maintain a release PR (Conventional Commits); on merge, publish NuGet + MCPB + MCP Registry + GHCR image |

Releases are automated with [release-please](https://github.com/googleapis/release-please): merge the
release PR it opens to ship. See [PUBLISH.md](PUBLISH.md).

## Project layout

```
AdrMcp/
├── Interfaces/   service contracts (IAdrRepository, ICodeLinkProvider, …)
├── Services/     repository, templates, validation, graph, search, embeddings, code-links
├── Tools/        Navigation / Authoring / Intelligence / Utility MCP tools
├── Models/       Adr, AdrStatus, AdrLink, CodeRef, response DTOs
├── ServerSetup.cs  shared DI (AddAdrMcp)
├── HttpHost.cs   Streamable HTTP host (--transport http)
└── Program.cs    entry point: stdio MCP host / lint / HTTP
```

---

<!-- portfolio-techstack:start -->

## Tech Stack

- **.NET 11**
- ModelContextProtocol
- xunit
- xunit.runner.visualstudio
- DiffPlex
- Markdig
- Microsoft.CodeAnalysis.CSharp
- Microsoft.Extensions.Hosting
- YamlDotNet

<!-- portfolio-techstack:end -->

## Roadmap

- [ ] Real embedding-backed semantic search for `search_adrs` / `detect_conflicts` (beyond term-vector similarity)
- [x] Roslyn-based `ICodeLinkProvider` for deep C# symbol resolution in `find_stale_adrs`
- [x] Additional ADR templates beyond MADR/Nygard (e.g. Y-statements)
- [ ] Editor extension (VS Code / JetBrains) to browse and visualize the decision graph
- [ ] Broaden the CI coverage gate and publish to additional package registries

See the [open issues](https://github.com/Atypical-Consulting/AdrMcp/issues) for details and to propose new ideas.

## Atypical MCP servers

Part of a suite of Model Context Protocol servers by Atypical Consulting:

- [RoselineMCP](https://github.com/Atypical-Consulting/RoselineMCP) — Roslyn code intelligence for AI agents
- [ASTral](https://github.com/Atypical-Consulting/ASTral) — structured code retrieval (tree-sitter)
- [AdrMcp](https://github.com/Atypical-Consulting/AdrMcp) — Architecture Decision Records over MCP
- [MarkdownInk](https://github.com/Atypical-Consulting/MarkdownInk) — Markdown rendering for the terminal

<!-- portfolio-sections:start -->

## Contributing

Contributions are welcome. Open an issue first to discuss any significant change.

1. Fork the repository and create your branch (`git checkout -b feat/my-feature`)
2. Commit your changes (`git commit -m 'feat: ...'`)
3. Push the branch and open a Pull Request

<!-- portfolio-sections:end -->

<!-- portfolio-nugetkeep:start -->
---
Built by [Atypical Consulting](https://www.atypical.consulting). We also make
[NuGetKeep](https://nugetkeep.com/?utm_source=github-readme&utm_medium=readme&utm_campaign=launch-2026-07),
a self-hosted NuGet server with supply-chain quarantine.
<!-- portfolio-nugetkeep:end -->

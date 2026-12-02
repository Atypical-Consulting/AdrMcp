# Releasing

Releases are automated with [release-please](https://github.com/googleapis/release-please) —
driven by [Conventional Commits](https://www.conventionalcommits.org/), not manual tags.

## How it works

1. Every push to `dev` runs the **release-please** workflow, which keeps an open **release PR**
   up to date: it computes the next version from the `feat:` / `fix:` / `feat!:` commits since the
   last release, and bumps `Directory.Build.props` (the `x-release-please-version` markers) and
   `CHANGELOG.md`.
2. **Merge the release PR** to ship. That tags `vX.Y.Z`, creates the GitHub Release, and — in the
   same workflow run, gated on `release_created` — packs and publishes:
   - runs `dotnet run build.cs -- verify-pack mcpb --version X.Y.Z` (see
     [Release targets](#release-targets-buildcs)), then attaches the `.nupkg` and the `.mcpb` bundle
     to the Release;
   - pushes the package to **NuGet.org**;
   - publishes the manifest to the **MCP Registry** (GitHub OIDC);
   - builds and pushes a multi-arch image to **`ghcr.io/atypical-consulting/adr-mcp`**.

`workflow_dispatch` runs the release-please job as a dry run (no release is created, so the
publish/docker jobs are skipped).

## Release targets (build.cs)

The packaging half of the `publish` job is [`build.cs`](build.cs), the same Isotope build CI uses
(needs the .NET 11 SDK). The release job runs one line:

```bash
dotnet run build.cs -- verify-pack mcpb --version X.Y.Z
```

| Target | Depends on | What it does |
|---|---|---|
| `stamp` | — | Sets `.version` and `.packages[0].version` in `.mcp/server.json`, and `.version` in `mcpb/manifest.json`, to `--version` (release-please's generic updater can't reach nested JSON paths). Edits the files in place. |
| `pack` | `compile`, `stamp` | Empties `./nupkg`, then `dotnet pack AdrMcp/AdrMcp.csproj -c Release --no-build -o ./nupkg`. |
| `verify-pack` | `pack` | Reads `.mcp/server.json` inside the `.nupkg`; fails when it is missing or its version is not `--version`, naming both versions. |
| `mcpb` | `stamp` | `npx -y @anthropic-ai/mcpb pack mcpb AdrMcp.mcpb` (needs Node.js; Linux or macOS, since `npx` is `npx.cmd` on Windows). |

`stamp` and `verify-pack` fail with `missing parameter 'version'` without `--version`. The package
version itself still comes from `Directory.Build.props`, so a local dry run such as
`dotnet run build.cs -- verify-pack mcpb --version 9.9.9` packs `AdrMcp.<props version>.nupkg` with a
9.9.9 manifest; revert the stamped manifests afterwards (`git checkout -- .mcp/server.json mcpb/manifest.json`).

NuGet login and push, the wait for NuGet indexing, the MCP Registry publish and the Docker image stay
in `release-please.yml`.

## Version bumps (pre-1.0)

`bump-minor-pre-major` is on, so before `1.0.0`: `feat:` → minor, `fix:`/`chore:` → patch,
`feat!:` / `BREAKING CHANGE` → minor. Write commit subjects accordingly.

## One-time setup — NuGet Trusted Publishing

Publishing uses **NuGet Trusted Publishing** (OIDC) — no long-lived API key. Configure it once:

1. On [nuget.org](https://www.nuget.org) → your account → **Trusted Publishing** → add a GitHub
   Actions policy:
   - **Repository owner:** `Atypical-Consulting`
   - **Repository:** `AdrMcp`
   - **Workflow file:** `release-please.yml`
   - **Environment:** *(leave empty)*
   - **Package owner / package:** `AdrMcp` (or a glob/pattern owned by your account)
2. Add a repository (or org) secret **`NUGET_USER`** = your nuget.org username.

The `publish` job's `NuGet/login` step exchanges the GitHub OIDC token (`id-token: write`) for a
short-lived (~1 h) key. Until `NUGET_USER` is set, the NuGet **and** MCP Registry steps skip
cleanly — the GitHub Release, `.mcpb` bundle, and GHCR image are still produced.

GHCR uses the built-in `GITHUB_TOKEN`; the MCP Registry uses GitHub OIDC — no other secrets.
release-please must be allowed to open PRs: **Actions → General → Allow GitHub Actions to create
and approve pull requests**.

## Install channels

```bash
# .NET global tool
dotnet tool install -g AdrMcp

# on-demand via dnx (no install; requires the .NET 10 SDK)
dnx AdrMcp --yes

# Docker
docker run --rm -i -v "$PWD:/workspace" ghcr.io/atypical-consulting/adr-mcp --adr-root /workspace/docs/adr
```

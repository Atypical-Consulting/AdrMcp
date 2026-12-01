# Contributing to AdrMcp

Thank you for your interest in contributing to AdrMcp! AdrMcp is an MCP server
for Architectural Decision Records (ADRs) — it lets an agent navigate, author,
validate, link, and analyze decision records stored as Markdown on disk. This
document explains how to get set up and how to submit changes.

## Code of Conduct

By participating in this project, you agree to abide by our
[Code of Conduct](CODE_OF_CONDUCT.md). In short:

- Be respectful and inclusive
- Welcome newcomers and help them get started
- Focus on constructive criticism
- Accept feedback gracefully

## Getting Started

### Prerequisites

1. Install the .NET 10.0 SDK, plus the .NET 11 SDK to run `build.cs` (the build CI runs)
2. Install an IDE (Visual Studio, VS Code with the C# Dev Kit, or JetBrains Rider)
3. Fork and clone the repository

### Development Environment Setup

```bash
# Clone your fork
git clone https://github.com/YOUR_USERNAME/AdrMcp.git
cd AdrMcp

# Add upstream remote
git remote add upstream https://github.com/Atypical-Consulting/AdrMcp.git

# Restore, build, and test
dotnet restore AdrMcp.slnx
dotnet build AdrMcp.slnx
dotnet test AdrMcp.slnx
```

### Run the CI build locally

CI runs `build.cs` at the repository root, an [Isotope](https://github.com/Atypical-Consulting/Isotope)
file-based build that needs the .NET 11 SDK. Run the same targets on your machine:

```bash
dotnet run build.cs                  # list the targets
dotnet run build.cs -- test          # restore, compile, test (the windows/macos legs)
dotnet run build.cs -- coverage      # restore, compile, test with coverage + 80% gate (the ubuntu leg)
dotnet run build.cs -- test --configuration Debug
```

The `coverage` target writes `AdrMcp.Tests/TestResults/coverage.cobertura.xml`, prints the line
coverage, and fails under 80% or when the report is missing.

## How to Contribute

### Reporting Issues

1. Check existing issues to avoid duplicates
2. Use the issue templates (bug report / feature request)
3. Include:
   - A clear description of the problem
   - Steps to reproduce, including the MCP tool called and its parameters
   - Expected vs actual behavior
   - Environment details (AdrMcp version, .NET SDK version, MCP client, OS)
   - Relevant logs or error messages

### Suggesting Features

1. Open a discussion first for major features
2. Explain the use case and the workflow you are trying to accomplish
3. Consider implementation complexity and how it fits the existing tool surface
4. Be open to alternative approaches

### Submitting Pull Requests

1. **Create a branch** for your feature/fix:
   ```bash
   git checkout -b feature/your-feature-name
   ```

2. **Make your changes**:
   - Follow existing code style and conventions
   - Add/update tests as needed
   - Update documentation if applicable
   - Keep commits focused and atomic

3. **Build and test your changes** (`dotnet run build.cs -- coverage` runs what CI gates on):
   ```bash
   dotnet build AdrMcp.slnx
   dotnet test AdrMcp.slnx

   # Run a specific test
   dotnet test AdrMcp.slnx --filter "FullyQualifiedName~YourTestName"
   ```

4. **Commit your changes** using conventional commit messages:
   ```bash
   git commit -m "feat: add coverage_report grouping option"
   ```

   Common prefixes:
   - `feat:` New feature
   - `fix:` Bug fix
   - `docs:` Documentation changes
   - `test:` Test additions/changes
   - `refactor:` Code refactoring
   - `perf:` Performance improvements
   - `chore:` Maintenance tasks

5. **Push and create a PR**:
   ```bash
   git push origin feature/your-feature-name
   ```
   Then open a pull request on GitHub.

## Development Guidelines

### Code Style

- Follow standard C# coding conventions
- Use meaningful names; keep methods small and single-purpose
- Add XML documentation comments for public APIs
- Use `async`/`await` for I/O (file reads/writes, provider calls)
- Prefer LINQ for collection operations where it improves readability

### Architecture Guidelines

AdrMcp is layered: **Tools → Services → Models/Interfaces**, wired via
dependency injection in `Program.cs` and hosted over stdio.

1. **MCP Tools** (`AdrMcp/Tools/`):
   - Grouped by concern: `NavigationTools`, `AuthoringTools`,
     `IntelligenceTools`, `UtilityTools`
   - Annotate tool methods with `[McpServerTool]` and describe every parameter
     with `[Description]`
   - Return responses consistently and handle errors gracefully
   - Mutating tools are **preview-by-default**: they must show the intended
     change and only apply it when the caller explicitly confirms

2. **Services** (`AdrMcp/Services/`):
   - Business logic lives here (repository, validation, graph, search,
     templates, lifecycle, code-link providers)
   - Depend on interfaces from `Interfaces/`, not concrete types

3. **Interfaces** (`AdrMcp/Interfaces/`):
   - Every swappable service has an interface (e.g. `IAdrRepository`,
     `IAdrValidator`, `ISearchService`, `ICodeLinkProvider`,
     `IEmbeddingProvider`)

4. **Storage / Models**:
   - ADRs are Markdown files in MADR 4.0 format under `docs/adr/`
   - Keep DTOs and records simple and well-documented

### Testing Guidelines

- Place tests under `AdrMcp.Tests/`, mirroring the source layout
- Name test classes with a `Tests` suffix and use descriptive method names
- Follow the Arrange-Act-Assert pattern
- Cover edge cases and error conditions, not just the happy path
- CI gates merges at **80% line coverage** — keep new code covered

## Pull Request Process

1. **Before submitting**:
   - Ensure all tests pass and coverage stays at or above 80%
   - Update documentation (README.md, CLAUDE.md, CHANGELOG.md) as needed
   - Rebase on the latest `dev`

2. **PR description**:
   - Link related issues
   - Describe what changed and why
   - Call out any breaking changes

3. **Review process**:
   - Address reviewer feedback promptly and keep discussions professional

4. **Merge requirements**:
   - All CI checks pass (build, tests, 80% coverage gate)
   - At least one approving review
   - No unresolved conversations

## Getting Help

- **GitHub Issues**: For bug reports and feature requests
- **GitHub Discussions**: For questions and ideas

Thank you for contributing to AdrMcp!

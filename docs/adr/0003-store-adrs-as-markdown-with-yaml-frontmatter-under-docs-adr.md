---
id: 3
title: Store ADRs as Markdown with YAML frontmatter under docs/adr
status: accepted
date: 2026-07-08
tags:
- storage
links:
- type: relates-to
  target: 0
- type: relates-to
  target: 2
- type: relates-to
  target: 4
- type: relates-to
  target: 5
- type: relates-to
  target: 10
code_refs:
- path: AdrMcp/Services/AdrRepositoryService.cs
  symbol: FrontmatterDto
- path: AdrMcp/Services/AdrOptions.cs
  symbol: ADR_ROOT
---

# Store ADRs as Markdown with YAML frontmatter under docs/adr

## Context and Problem Statement

Decision records must live where the code lives, survive without a running service, and carry typed data (status, links, code references) that tools can validate and traverse.

## Considered Options

- Markdown files with YAML frontmatter under `docs/adr/`
- A database such as SQLite
- Plain Nygard Markdown with no frontmatter

## Decision Outcome

Chosen option: **one Markdown file per decision under `docs/adr/`, with YAML frontmatter** for `id`, `title`, `status`, `date`, `tags`, typed `links` and `code_refs`. The default authoring format is MADR 4.0; the root is configurable with `--adr-root` or `ADR_ROOT`.

## Consequences

- Good: git-native, reviewable in pull requests, diff-able, no database to deploy.
- Good: frontmatter gives links and code references a stable, machine-checkable shape.
- Bad: the service parses and rewrites files, so rendering must stay canonical to avoid noisy diffs.
- Bad: no query engine; search is computed over the loaded files.

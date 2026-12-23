---
id: 5
title: Read frontmatter-less Nygard ADRs by filename convention
status: accepted
date: 2026-07-09
tags:
- templates
- compatibility
links:
- type: relates-to
  target: 3
code_refs:
- path: AdrMcp/Services/AdrRepositoryService.cs
  symbol: TryParseLegacyNygard
---

# Read frontmatter-less Nygard ADRs by filename convention

## Context and Problem Statement

Many projects already have ADRs in the original Nygard or adr-tools layout: `NNNN-slug.md`, no YAML frontmatter, status in a `## Status` section. Requiring a migration first would stop them from trying the server.

## Considered Options

- Read legacy files in place and upgrade on first write
- Require a one-off migration to frontmatter
- Ignore files without frontmatter

## Decision Outcome

Chosen option: **parse files named `NNNN-slug.md` that have no frontmatter**, recovering title, date and status from the body (including a `Superseded by` line). The first mutating tool call on such a file upgrades it to frontmatter, and because writes are preview-by-default the added frontmatter appears as a visible diff first.

## Consequences

- Good: existing corpora work immediately, with no migration step.
- Good: the upgrade is explicit and reviewable (see ADR-0002).
- Bad: heuristic parsing of free-form prose can misread unusual files.
- Bad: two on-disk dialects must be supported.

---
id: 10
title: Support multiple ADR roots as scopes with per-root numbering
status: accepted
date: 2026-12-23
tags:
- storage
- monorepo
links:
- type: relates-to
  target: 3
code_refs:
- path: AdrMcp/Services/AdrOptions.cs
  symbol: AdrRootSpec
- path: AdrMcp/Services/AdrRepositoryService.cs
  symbol: NextId
---

# Support multiple ADR roots as scopes with per-root numbering

## Context and Problem Statement

Monorepos keep decisions per team or service, each with its own `docs/adr`. One server should read them all without forcing a single global numbering.

## Considered Options

- Several named roots (scopes), each numbered independently
- One merged root with global numbering
- One server instance per root

## Decision Outcome

Chosen option: **repeat `--adr-root name=path`** (a bare path also works and derives the scope name from the folder; or a path list in `ADR_ROOT`). Each root is a scope with its own numbering, so ids collide across scopes and are addressed as `scope/id`; links across scopes use that form and are written on both sides. With a single root nothing changes, and tools that create records require an explicit scope on multi-root servers.

## Consequences

- Good: teams keep independent numbering and folders.
- Good: one server gives a cross-team view and cross-scope links.
- Bad: ids are ambiguous without the scope, so callers must qualify them.
- Bad: some tools still read across scopes unqualified; the surface is not yet uniformly scoped.

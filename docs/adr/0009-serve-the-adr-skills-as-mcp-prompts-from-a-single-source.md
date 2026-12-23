---
id: 9
title: Serve the ADR skills as MCP prompts from a single source
status: accepted
date: 2026-12-23
tags:
- host
- prompts
- skills
links:
- type: relates-to
  target: 1
- type: relates-to
  target: 8
code_refs:
- path: AdrMcp/Prompts/AdrPrompts.cs
  symbol: McpServerPromptType
- path: AdrMcp/AdrMcp.csproj
  symbol: skills/adr-author.md
---

# Serve the ADR skills as MCP prompts from a single source

## Context and Problem Statement

The `adr-author`, `adr-review` and `adr-supersede` skills guide agents through good ADR practice, but only Claude Code reads `.claude/skills/`. Other MCP clients should get the same guidance, without a second copy that can drift.

## Considered Options

- Embed the existing `SKILL.md` files and serve them as prompts
- Maintain separate prompt text in C#
- Leave the skills Claude-only

## Decision Outcome

Chosen option: **embed `.claude/skills/*/SKILL.md` in the assembly and serve them as MCP prompts**, with the Claude routing frontmatter stripped. Prompts register in `ServerSetup.AddAdrMcp`, so stdio and HTTP both serve them. A test checks the embedded text against the files on disk.

## Consequences

- Good: one source of truth for the skill and the prompt.
- Good: any MCP client can use the guidance.
- Bad: the Dockerfile must copy `.claude/skills/` for the build.
- Bad: editing a skill changes the shipped prompt, so skill edits need the same care as code.

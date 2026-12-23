---
id: 2
title: Make every mutating tool preview-by-default
status: accepted
date: 2026-07-08
tags:
- tools
- safety
links:
- type: relates-to
  target: 3
code_refs:
- path: AdrMcp/Tools/AuthoringTools.cs
  symbol: previewOnly
- path: AdrMcp/Tools/UtilityTools.cs
  symbol: previewOnly
---

# Make every mutating tool preview-by-default

## Context and Problem Statement

An agent calling these tools edits files the user owns and reviews in git. A wrong or surprising write is cheap to make and annoying to undo, and the human is usually not watching each call.

## Considered Options

- Preview by default, apply on an explicit `previewOnly = false`
- Always write immediately and rely on git to undo
- Ask for confirmation through a separate confirm tool

## Decision Outcome

Chosen option: **every mutating tool takes `previewOnly = true` by default** and returns the intended file changes as a unified diff. The caller applies the change by repeating the call with `previewOnly = false`.

## Consequences

- Good: the human sees the exact diff before anything is written.
- Good: previews are cheap, so an agent can iterate on a draft safely.
- Bad: applying a change costs a second call.
- Bad: every new mutating tool must keep the convention; forgetting it silently breaks the safety guarantee.

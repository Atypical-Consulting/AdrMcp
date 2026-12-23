---
id: 6
title: Target .NET 11
status: accepted
date: 2026-12-22
tags:
- build
- platform
links:
- type: relates-to
  target: 1
- type: relates-to
  target: 7
code_refs:
- path: AdrMcp/AdrMcp.csproj
  symbol: net11.0
- path: .github/workflows/ci.yml
  symbol: 11.0.x
---

# Target .NET 11

## Context and Problem Statement

The server and its tests need a single runtime target, and the build tooling (a file-based `build.cs`) and CI must agree with it.

## Considered Options

- Target .NET 11
- Stay on the previous LTS
- Multi-target

## Decision Outcome

Chosen option: **target `net11.0`** for the server and the tests, with CI installing the `11.0.x` SDK. This was a breaking change (`build!`, #40).

## Consequences

- Good: one target, current language and runtime features.
- Bad: contributors and CI need the .NET 11 SDK installed.
- Bad: users need the .NET 11 runtime unless they use the Docker image or a packed tool.

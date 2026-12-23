---
id: 7
title: Build with an Isotope build.cs and release with release-please
status: accepted
date: 2026-12-01
tags:
- build
- release
links:
- type: relates-to
  target: 6
code_refs:
- path: build.cs
  symbol: Isotope
- path: release-please-config.json
  symbol: release-type
---

# Build with an Isotope build.cs and release with release-please

## Context and Problem Statement

Contributors and CI should run the same build steps, and releases should follow from commit history rather than manual version bumps.

## Considered Options

- A file-based `build.cs` (Isotope) plus release-please
- Shell scripts and workflow YAML only
- Manual versioning and changelog

## Decision Outcome

Chosen option: **one C# file-based build, `dotnet run build.cs -- <target>`**, that contributors and the main CI jobs run the same way (restore, compile, test, coverage, plus the release targets), with an 80% line-coverage gate. **release-please** on `dev` turns Conventional Commits into versions and `CHANGELOG.md` and bumps `Directory.Build.props`.

## Consequences

- Good: little divergence between local and CI builds.
- Good: releases need no manual version or changelog edits.
- Bad: commit messages must follow Conventional Commits or the release notes suffer.
- Bad: the build depends on the Isotope tooling.

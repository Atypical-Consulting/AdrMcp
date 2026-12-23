---
id: 4
title: Put code linking and embeddings behind provider interfaces
status: accepted
date: 2026-07-08
tags:
- architecture
- code-links
- search
links:
- type: relates-to
  target: 3
code_refs:
- path: AdrMcp/Interfaces/ICodeLinkProvider.cs
  symbol: ICodeLinkProvider
- path: AdrMcp/Interfaces/IEmbeddingProvider.cs
  symbol: IEmbeddingProvider
- path: AdrMcp/Services/LexicalEmbeddingProvider.cs
  symbol: LexicalEmbeddingProvider
---

# Put code linking and embeddings behind provider interfaces

## Context and Problem Statement

Linking decisions to code and searching them semantically both have heavy, language-specific best answers (Roslyn symbol resolution, real embedding models). Shipping one of them would add dependencies and tie the server to one language.

## Considered Options

- Provider interfaces with dependency-free defaults
- Bundle a Roslyn-based resolver and a real embedding model
- Offer no code linking or semantic search

## Decision Outcome

Chosen option: **`ICodeLinkProvider` and `IEmbeddingProvider` seams with language-agnostic defaults**: `FileSystemCodeLinkProvider` checks that the file exists and the symbol text appears in it, and `LexicalEmbeddingProvider` builds term vectors. Intelligence tools resolve code references through the interface rather than touching source files themselves.

## Consequences

- Good: no heavy dependencies; works for any language.
- Good: deeper providers can be added without touching the tools.
- Bad: the defaults are approximate; a symbol mentioned in a comment still resolves.
- Bad: one more abstraction to keep intact.

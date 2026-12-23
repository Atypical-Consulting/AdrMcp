---
id: 8
title: Offer Streamable HTTP as an opt-in transport, loopback by default
status: accepted
date: 2026-12-23
tags:
- host
- transport
- security
links:
- type: relates-to
  target: 1
- type: relates-to
  target: 9
code_refs:
- path: AdrMcp/HttpHost.cs
  symbol: IsAuthorized
- path: AdrMcp/Services/AdrOptions.cs
  symbol: HttpToken
---

# Offer Streamable HTTP as an opt-in transport, loopback by default

## Context and Problem Statement

Stdio (ADR-0001) gives one server per client. Teams and containers want one shared server reachable over the network, but the ADR tools can write files, so an HTTP endpoint must not be open to anyone who can reach the port.

## Considered Options

- Opt-in Streamable HTTP, bound to loopback by default, with an optional bearer token
- HTTP always on, bound to all interfaces
- Keep stdio only and let users bridge it

## Decision Outcome

Chosen option: **`--transport http` (or `ADR_TRANSPORT=http`)**, serving the MCP endpoint at `/mcp` on `http://127.0.0.1:3001` unless `--http-url` says otherwise. Stdio stays the default. An optional `--http-token` requires `Authorization: Bearer <token>` (a missing or wrong token gets 401). Requests with a non-loopback `Origin` header get 403 as a DNS-rebinding defence. Listening on a non-loopback URL without a token (a blank token counts as none) logs a warning.

## Consequences

- Good: a shared or containerised server is possible; the Docker image can run it.
- Good: the default posture is safe; nothing listens beyond the local machine unless the operator asks.
- Bad: a token-less non-loopback bind only warns; it is not refused.
- Bad: concurrent sessions share singleton services; mutating tools serialise behind one process-wide lock (`IAdrRepository.Exclusive`), which is simple but global.

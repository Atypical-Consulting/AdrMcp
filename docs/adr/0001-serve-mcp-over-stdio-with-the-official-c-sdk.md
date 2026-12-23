---
id: 1
title: Serve MCP over stdio with the official C# SDK
status: accepted
date: 2026-07-08
tags:
- host
- transport
links:
- type: relates-to
  target: 6
- type: relates-to
  target: 8
- type: relates-to
  target: 9
code_refs:
- path: AdrMcp/Program.cs
  symbol: WithStdioServerTransport
- path: AdrMcp/AdrMcp.csproj
  symbol: ModelContextProtocol
---

# Serve MCP over stdio with the official C# SDK

## Context and Problem Statement

MCP clients such as Claude Code and Claude Desktop launch local servers as child processes and talk to them over standard input and output. AdrMcp needs a transport those clients can use with no network setup, and a protocol implementation we do not have to maintain.

## Considered Options

- Stdio transport with the official `ModelContextProtocol` C# SDK
- Streamable HTTP as the only transport
- A hand-rolled JSON-RPC loop

## Decision Outcome

Chosen option: **stdio with the official `ModelContextProtocol` C# SDK**, because it is the transport every local MCP client spawns by default and the SDK handles the protocol, tool discovery and schema generation. Stdout is reserved for protocol frames, so all logging goes to stderr (`Program.cs`).

## Consequences

- Good: zero configuration; no port, no auth surface, one process per client.
- Good: tools are plain attributed C# methods, so there is no protocol code to maintain.
- Bad: one server process per client; sharing a server needs another transport (see ADR-0008).
- Bad: any stray write to stdout corrupts the protocol, so nothing may print there.

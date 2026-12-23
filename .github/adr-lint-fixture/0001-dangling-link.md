---
id: 1
title: Fixture with a dangling link
status: accepted
date: 2026-12-23
links:
- type: relates-to
  target: 42
---

# Fixture with a dangling link

## Context and Problem Statement

This fixture exists so CI can prove that the lint Action fails on a broken corpus.

## Decision Outcome

It links to ADR 42, which does not exist.

## Consequences

The lint reports exactly one dangling-link error.

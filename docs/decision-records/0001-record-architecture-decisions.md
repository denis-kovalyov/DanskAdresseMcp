# 0001. Record architecture decisions

- Status: Accepted
- Date: 2026-12-07

## Context

The rules in CLAUDE.md say *what* the code must do (errors as values, no raw DAWA JSON, one HTTP class), but not *why*.
Without the reasons, a contributor or an AI assistant cannot tell a rule that protects something from an accident of
history, and either breaks it or keeps it when it no longer applies.

## Decision

We will record each significant architecture decision as a short ADR in `docs/decision-records/`, numbered in order,
using the format in [template.md](template.md).

## Consequences

- New decisions get a record in the same pull request that makes them.
- Accepted records are not edited except for their status; a changed decision gets a new record that supersedes the old.
- CLAUDE.md stays a short list of rules and points here for the reasons.

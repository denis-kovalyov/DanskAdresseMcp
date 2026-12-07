# 0006. HTTP resilience and one deadline per tool call

- Status: Accepted
- Date: 2026-12-07

## Context

Remote APIs fail transiently, and some tools make several requests (a distance can need up to four lookups). MCP
clients have their own time limit per tool call; if the server exceeds it, the client gives up and the model learns
nothing useful. Hand-written retry loops in each call would be inconsistent and hard to test.

## Decision

The `DawaClient` HttpClient uses `AddStandardResilienceHandler()` (retries with backoff, circuit breaker, per-attempt
and total timeouts). On top of that, each tool call runs under one overall deadline, `ServerOptions.ToolTimeout`
(`DanskAdresseMcp__ToolTimeoutSeconds`, default 50 s, 1–600), applied in the tool layer and linked to the client's
cancellation token.

## Consequences

- Retries and timeouts are configured in one place and tested once, on `DawaClient`.
- A single request gives up after the handler's defaults: 10 s per attempt and 30 s in total. The tool deadline only
  matters when a call makes several requests, or when it is set below 30 s, so raising it does not help one slow request.
- When the deadline expires, the model gets a tool error saying the call took too long and to try again, before the
  client's own limit cuts it off. The default stays below the usual client limits.
- The client's own cancellation is still propagated as an exception, as the MCP SDK expects.

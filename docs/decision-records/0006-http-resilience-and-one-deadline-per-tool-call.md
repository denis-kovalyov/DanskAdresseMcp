# 0006. HTTP resilience and one deadline per tool call

- Status: Accepted
- Date: 2026-12-07

## Context

Remote APIs fail transiently, and some tools make several requests (a distance can need up to four lookups). MCP
clients have their own time limit per tool call; if the server exceeds it, the client gives up and the model learns
nothing useful. Hand-written retry loops in each call would be inconsistent and hard to test.

## Decision

The `DawaClient` HttpClient uses `AddStandardResilienceHandler()` (retries with backoff, circuit breaker, per-attempt
and total timeouts), with one change to its retry rule: retries wait at most 5 s, and a response whose `Retry-After`
asks for longer is not retried. On top of that, each tool call runs under one overall deadline, `ServerOptions.ToolTimeout`
(`DanskAdresseMcp__ToolTimeoutSeconds`, default 50 s, 1–600), applied in the tool layer and linked to the client's
cancellation token.

## Consequences

- Retries and timeouts are configured in one place and tested once, on `DawaClient`.
- A single request gives up after the handler's defaults: 10 s per attempt and 30 s in total. The tool deadline only
  matters when a call makes several requests, or when it is set below 30 s, so raising it does not help one slow request.
- Retries wait at most 5 s. A response whose `Retry-After` asks for longer (e.g. a 429 when the quota is used up, or a
  503 for maintenance) is not retried, so the model gets the API's answer at once instead of a timeout. Going back to
  the unmodified `AddStandardResilienceHandler()` would bring back a 30 s wait on a used-up quota; `CompositionTests`
  guards this.
- When the deadline expires, the model gets a tool error saying the call took too long and to try again, before the
  client's own limit cuts it off. The default stays below the usual client limits.
- The client's own cancellation is still propagated as an exception, as the MCP SDK expects.

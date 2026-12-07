# 0008. Tests use recorded responses, not real APIs

- Status: Accepted
- Date: 2026-12-05

## Context

Tests that call DanskAdresseAPI would need a key in CI, be slow and flaky, and change when the data changes.
Hand-written JSON, on the other hand, tends to match what the parser expects rather than what the API really returns.

## Decision

No test calls a real API: HTTP goes through `FakeHttpHandler`. Happy paths use real responses recorded with the exact
URLs the server sends, stored in `tests/DanskAdresseMcp.Tests/Fixtures/` and documented in its README. Hand-written
JSON is used only for edge cases (HTML pages, empty bodies, wrong shapes). Expected values come from reading the
fixture or an independent calculation, never from running the code.

## Consequences

- Tests are fast, deterministic and need no secrets; they still exercise the real response format.
- Fixtures can go stale when the API changes. Refreshing one means recording it again and re-deriving the expected
  values.
- Fixtures must never contain an API key or personal data, so they use public addresses such as Københavns Rådhus.

# 0004. Errors are values, worded for the model

- Status: Accepted
- Date: 2026-12-05

## Context

The reader of every error is a language model, which can only recover if the error says what was wrong and what to do
next ("use SearchAddresses to find the id", "latitude and longitude look swapped"). Most failures here are expected:
bad input, an unknown id, a missing key, a slow or failing API. Exceptions for these would be caught far from where
the useful wording is known, and an unhandled exception surfaces as a generic protocol error the model cannot act on.

## Decision

Services and the client return `Result<T>`, which holds either a value or an `Error(ErrorKind, Message)`. Messages are
written where the failure is understood. The tool layer turns a failed result into
`CallToolResult { IsError = true }` and may add tool-specific hints, because only it knows tool names. Only the
caller's cancellation is thrown.

## Consequences

- Every failure path is visible in method signatures and easy to test without catching exceptions.
- Code below `Tools/` never mentions tool or parameter names; the tool layer adds such hints by `ErrorKind`.
- Error messages are part of the product: changing their wording changes how the model behaves, and tests assert on
  them.

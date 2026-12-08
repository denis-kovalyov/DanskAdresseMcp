# Architecture decision records

Each record explains one decision that shapes the code: the situation, what was decided, and what follows from it.
The format is Michael Nygard's [lightweight ADR](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions).

| # | Decision | Status |
|---|---|---|
| [0001](0001-record-architecture-decisions.md) | Record architecture decisions | Accepted |
| [0002](0002-use-danskadresseapi-as-the-address-source.md) | Use DanskAdresseAPI as the address source | Accepted |
| [0003](0003-ship-as-a-self-contained-stdio-server-via-nuget.md) | Ship as a self-contained stdio server via NuGet | Accepted |
| [0004](0004-errors-are-values-worded-for-the-model.md) | Errors are values, worded for the model | Accepted |
| [0005](0005-typed-dtos-and-our-own-output-model.md) | Typed DTOs and our own output model | Accepted |
| [0006](0006-http-resilience-and-one-deadline-per-tool-call.md) | HTTP resilience and one deadline per tool call | Accepted |
| [0007](0007-straight-line-distances.md) | Straight-line distances | Accepted |
| [0008](0008-tests-use-recorded-responses-not-real-apis.md) | Tests use recorded responses, not real APIs | Accepted |
| [0009](0009-pre-commit-checks-with-husky-net.md) | Pre-commit checks with Husky.Net | Accepted |
| [0010](0010-detect-ai-coding-shortcuts-with-slopwatch.md) | Detect AI coding shortcuts with Slopwatch | Accepted |

## Adding a record

1. Copy [template.md](template.md) to `NNNN-short-title.md` with the next number.
2. Fill it in, set the status to `Proposed`, and add it to the table above.
3. When it is agreed, set the status to `Accepted`. Records are not rewritten later: to change a decision, write a new
   record and set the old one to `Superseded by NNNN`.

# DanskAdresseMcp review checklist

Project rules a reviewer checks. Each comes from CLAUDE.md, an ADR in `docs/decision-records/`, or a bug found in an
earlier review. When a review finds a new kind of problem, add one line here.

## Layers (ADR 0004, 0005)

- Dependencies point down only: Tools → domain (`Addresses/`, …) → clients (`Dawa/`, …) → `Common/`.
  Nothing below `Tools/` references `ModelContextProtocol`, tool names or tool parameter names.
- One class per external API does HTTP (`DawaClient`, …). No `HttpClient` use anywhere else.
- Upstream JSON is parsed into typed DTOs; no `JsonNode` walking. Upstream coordinates `[lon, lat]` are mapped
  in exactly one place.
- System.Text.Json doesn't apply nullability to collection elements, and `RespectRequiredConstructorParameters` makes
  every parameter without a default required: parse list items one by one; give optional DTO parameters `= null`.
- Tools return our own output model serialized with `Json.Options`; never raw upstream JSON.

## Errors (ADR 0004)

- Expected failures are `Result<T>` values, never exceptions. Only caller cancellation is thrown.
- Every exception an HTTP call can raise is turned into an `Error`: `HttpRequestException`, `JsonException`,
  `NotSupportedException`, `TimeoutRejectedException` **and the other Polly rejections**
  (`ExecutionRejectedException`: open circuit, rate limiter). An escaping exception is a must-fix.
- `catch (OperationCanceledException)` distinguishes the caller's token from timeouts.
- One bad record in a list is skipped, not allowed to fail the whole list; a single requested record that's bad
  fails with `UnusableRecord`.
- Error messages tell the model how to fix the input, and name the parameter. Hints only where they're true
  (e.g. "use SearchAddresses" only for free text).
- A 200 with HTML, an empty body, `null` or the wrong JSON shape is an error in every tool, never a success or an
  empty result.
- A duplicate JSON property, a lone `\uD800` or a non-string value in a field we read is an `Error`, never a silent
  success or an exception; tests cover objects, list items and error bodies.
- A tool with several inputs checks all of them before the first request.
- An id unknown as an address is tried as an access address; if that fails too, the error still says the address was
  not found.
- Reading a response body can throw too: an unknown charset in `Content-Type` raises `InvalidOperationException`.

## Timeouts and resilience (ADR 0006)

- The tool's deadline (`ServerOptions.ToolTimeout`) is the only limit for a whole tool call. A single HTTP request is
  limited by the standard resilience handler (10 s per attempt, 30 s per request including retries). Don't add other
  timeouts in clients or services, and don't describe the tool deadline as if it limited a single request.
- HttpClients get resilience from `Microsoft.Extensions.Http.Resilience`, not hand-written retry loops.

## Configuration and startup

- Settings via `IOptions<T>` with validation (`ValidateOnStart` where a bad value makes the server useless).
  No `Environment.GetEnvironmentVariable`.
- No `static` mutable state (caches, semaphores) in services; shared state lives in a singleton registered in DI.
- stdout is the MCP channel: nothing writes to `Console.Out`.
- The API key is normalized once at startup (whitespace, line breaks, `Bearer `, non-ASCII); each correction or
  unusable key logs a warning that never contains the key.

## Model-facing surface

- `[Description]` texts say what the tool returns, its limits and when to use it; they match the behaviour.
- Numbers in `[Description]` texts are covered by a test against the constants.
- Changing or removing a tool, parameter, output field or environment variable is breaking: CHANGELOG
  **Breaking** entry with what clients must change.
- Optional extras (e.g. an image) default to off when they cost the model many tokens.

## Formatting and data

- Numbers in URLs and messages use the invariant culture.
- Reverse geocoding checks the distance to the address it got: a point whose nearest Danish address is over the limit
  (Malmö, Flensburg, Gothenburg) is an error.
- JSON output keeps æ/ø/å readable (`Json.Options`).
- Third-party services (OpenStreetMap etc.): identifying User-Agent with the current version, attribution in
  results, respect their usage policy (caching, concurrency, no hard-coded replaceable URLs).

## Tests (ADR 0008)

- No real API calls; `FakeHttpHandler` only. Happy paths use recorded fixtures; hand-written JSON only for edge cases.
- Expected values come from the fixture or an independent calculation.
- Generic HTTP failure handling is tested once on the client; per tool: validation, one error path, one happy path.
- No API keys or personal data in fixtures, including residential addresses (an address with a door, or any address
  that identifies someone's home). Units of a public building (floor, no door) are fine. Fixtures trimmed to what tests need.
- Roughly as many test lines as production lines; `[Theory]` over near-identical `[Fact]`s.
- A test for a safety mechanism (validation, a guard, a fallback) must fail when that mechanism is removed.
- Culture-sensitive tests (URLs and messages with numbers) also run under `da-DK`; CI's locale hides the bug.

## Build and repository

- The build must work without a `.git` folder (e.g. a ZIP download).
- Hook scripts are committed as executable (`100755`).
- Links in README.md are absolute: it is also the NuGet package page.
- The csproj version, both `server.json` versions and `serverInfo.version` agree; the `server.json` description is at
  most 100 characters; the README has the `mcp-name:` line with the `server.json` name.
- The README's Claude Desktop example uses `mcpServers`; no user documentation says `appsettings.json` works;
  publishing steps pack into a clean folder.

## Simplicity

- No code for features that don't exist yet; no interfaces or abstractions with a single implementation "for tests".
- New or changed Slopwatch suppressions need a convincing justification; prefer fixing the code. They are
  `// slopwatch-ignore: SWnnn <justification>` comments on the line above the finding, not file-wide config entries.
- `.slopwatch/baseline.json` stays empty. Never run `--update-baseline` to get past a finding: fix the code, or add a
  narrow suppression with a justification.
- Comments explain *why* in one or two lines; no review history in comments.
- New dependency or design choice → ADR. User-visible change → one line under `Unreleased` in CHANGELOG.md.

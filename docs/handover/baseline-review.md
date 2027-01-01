# Review: baseline

**Verdict: needs fixes.** No high findings; three medium findings (F1–F3) should be fixed. Seven are low.

- **Reviewed:** `main` at `0c92a49`, the whole tree, in a clone outside the repository. There is no plan or done file.
- **Rules:** `CLAUDE.md`, ADRs 0001–0010, `.claude/skills/pr-review/checklist.md`. `docs/handover/README.md` is not on
  `main` or on the current branch; the version on `chore/milestone-workflow` (`da2c5ef`) was used (F10).
- **Tests:** 123 passed, 0 failed, on the .NET 11.0.0 runtime (linux-x64), also with the `da_DK` locale.
- **How it was built:** NuGet and the .NET 11 SDK download were not reachable. The sources were compiled directly with
  the C# compiler of SDK 10.0.116 against the .NET 11 runtime and the package DLLs from existing build output.
- **Not run:** `dotnet build`, `dotnet format`, Slopwatch, gitleaks, `dotnet pack` and the CI status. Build warnings
  are therefore not checked.
- **Probes:** extra tests in the clone (bad bodies through every tool, API keys, culture), the server over stdio, and
  the real `HttpClient` against a local socket. Four reverse lookups used the installed server and the live API; which
  commit that server was built from is not known.

## Findings

### F1 (medium) An unknown charset in a response escapes as an exception

`src/DanskAdresseMcp/Dawa/DawaClient.cs:57`

- **Problem:** `ReadAsStringAsync` throws `InvalidOperationException` when `Content-Type` names a charset .NET doesn't
  know, and no `catch` handles it. The checklist calls an escaping exception a must-fix.
- **Verified:** through the real `HttpClient`, `text/html; charset=windows-1252` and `charset=utf8` (no hyphen) throw for
  200, 404 and 502. `utf-8` and `iso-8859-1` work. The model would then get only the SDK's "An error occurred invoking …",
  and a 404 with such a body never reaches the access-address fallback.
- **Fix:** read the bytes and decode them as UTF-8:
  `Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(ct))`. Tried in the clone: these become normal
  tool errors and the 123 tests pass. Add the charset cases to `GetAddressAsync_turns_every_response_into_a_result`.

### F2 (medium) A damaged API key gives a misleading error and no warning

`src/DanskAdresseMcp/Options.cs:12-21`, `ServiceCollectionExtensions.cs:32`, `Program.cs:24`

- **Problem:** the key is normalized on each read, not once at startup, and only outer whitespace and one `Bearer ` are
  removed. The only startup warning is for a missing key.

| Configured key | Result today |
|---|---|
| Line break inside | `FormatException` while the tool is created; the call returned "An error occurred invoking 'GetAddress'." |
| Non-ASCII (`é`, a zero-width space, curly quotes) | "DanskAdresseAPI is not reachable (Request headers must contain only ASCII characters.)", which points at the network |
| `Bearer` + tab + key, or `Bearer Bearer key` | The prefix is sent as part of the key |
| `Bearer` alone | Sent as the key `Bearer`; no "missing key" warning |
| Space inside | Sent unchanged |
| Outer whitespace, or `Bearer key` | Works, but without a warning |

- **Verified:** probes through the real registrations, the server over stdio (line break), and the real `HttpClient`
  (non-ASCII). The key did not appear in stderr in the stdio runs.
- **Fix:** normalize once at startup: remove all whitespace and line breaks and any `Bearer` prefix. Treat a key with
  non-ASCII characters as unusable, with an error that names `DkOpenData__DanskAdresseApi__ApiKey`. Log one warning per
  correction, never the key. Test each case.

### F3 (medium) A duplicate JSON property is accepted, and the last value wins

`src/DanskAdresseMcp/Dawa/DawaClient.cs:20-24`

- **Problem:** an address with two `id` values, or a search result with two `tekst` values, is returned as a success
  with the second value.
- **Verified:** all four tools return a success for a body with a duplicate property.
- **Fix:** `AllowDuplicateProperties = false` in `JsonOptions`. Tried in the clone: duplicates in the fields we read
  become errors, nothing throws, and the 123 tests pass. Duplicates inside properties the DTOs don't map are still
  skipped, which is harmless. Add a test for an object, a list item and an error body.

### F4 (low) No test fails when messages stop using the invariant culture

`src/DanskAdresseMcp/Addresses/AddressService.cs:158`; `tests/DanskAdresseMcp.Tests/Dawa/DawaClientTests.cs:189`

- **Problem:** the code is right, but only the URL test sets `da-DK`.
- **Verified:** with `Invariant()` changed to the current culture, all 123 tests pass under an English/invariant locale,
  as on the CI runners; 4 fail under `da_DK`. The same change to the reverse URL is caught under both.
- **Fix:** run the reverse-geocoding message tests under `da-DK` too.

### F5 (low) The README has no `mcp-name:` line

`README.md`

- **Problem:** the MCP Registry checks a NuGet package's ownership through this line in the packed README. ADR 0003 and
  the changelog say `server.json` is for the registry; `docs/architecture.md:86` says the server isn't listed there.
- **Verified:** a search of the whole tree. The registry rule is from the reviewer's knowledge, not looked up.
- **Fix:** add `<!-- mcp-name: io.github.denis-kovalyov/DanskAdresseMcp -->` before the next package version, and test
  that it equals `name` in `server.json`.

### F6 (low) A point just across the border returns a Danish address without its distance

`src/DanskAdresseMcp/Tools/AddressTools.cs:45`, `Addresses/AddressService.cs:84-89`

- **Problem:** the description suggests that a point in Germany is an error. Within 3 km of a Danish address it is a
  success, and the result doesn't say how far away the address is.
- **Verified:** live, (54.8235, 9.4225), on the German side by the reviewer's reading of the map, returned an address
  about 970 m away.
- **Fix:** add the distance to the result (a new output field), or say in the description that a point up to 3 km across
  the border gets the nearest Danish address.

### F7 (low) Wrong argument types give the model an error it can't act on

`src/DanskAdresseMcp/Tools/AddressTools.cs`, `Program.cs:16-19`

- **Problem:** arguments are bound by the MCP SDK before our code runs, so ADR 0004's "worded for the model" doesn't apply.
- **Verified over stdio:** `{"id": 5}`, a missing `id`, `"latitude": "55,6"` and `"maxResults": "x"` return only "An error
  occurred invoking '…'." A lone `\uD800` in an argument name or value returns JSON-RPC error -32603. The server keeps
  running in every case. A duplicate argument is accepted, last value wins.
- **Fix:** check whether the SDK's call-tool filter can name the bad parameter; otherwise record it as a known limit.

### F8 (low) The server reads `appsettings.json` from the client's working directory

`src/DanskAdresseMcp/Program.cs:9`

- **Problem:** `Host.CreateApplicationBuilder` loads it, although the docs say settings come from environment variables.
  A client that starts the server in a project folder makes it read that project's file.
- **Verified:** with an invalid `appsettings.json` in the working directory the server exits at startup with
  `InvalidDataException`.
- **Fix:** remove the JSON configuration sources, or set the content root to `AppContext.BaseDirectory`.

### F9 (low) Nothing checks that the built server offers its tools

`src/DanskAdresseMcp/Program.cs:19`, `.github/workflows/package.yml:99`

- **Problem:** the tests don't run `Program.cs`, and the smoke test only sends `initialize`. Removing
  `.WithTools<AddressTools>()` would pass both.
- **Verified:** by reading. The server itself is fine: `tools/list` returned all four tools.
- **Fix:** send `tools/list` in the smoke test and check the names.

### F10 (low) The workflow description is not on `main`

- **Problem:** `docs/handover/README.md`, `docs/PROGRESS.md` and the workflow section of `CLAUDE.md` exist only on
  `chore/milestone-workflow`, so a reviewer on `main` or `feature/nearby-infrastructure` can't follow them.
- **Fix:** merge that branch first.

## Earlier review lessons

| # | Lesson | Result |
|---|---|---|
| 1 | Bad 200 is an error | **Checked, fine** for the bodies listed: HTML, empty, whitespace, `null`, string, number, `true`, wrong shape, `[1,2]`, `[null]` and truncated JSON are errors in all four tools, for ids and free text. Related: F1 (charset). An empty string as `id` or text is accepted |
| 2 | Duplicate property, lone `\uD800`, non-string value | **F3** for duplicates. Non-string values are errors. A lone `\uD800` is an error in a field we read and in a top-level property name; in a nested name or value the DTOs don't map it is usually skipped and the call succeeds. Nothing threw, also not in error bodies. Tool arguments: F7 |
| 3 | Reverse geocoding far away | **Checked, fine.** Live: Malmö 15.7 km, Flensburg 4.4 km, Gothenburg 63.3 km, all errors. In the clone, with a stand-in nearest address, all three are errors too; 2.9 km is accepted and 3.1 km rejected. Near the border: F6 |
| 4 | API key normalized once, with warnings | **F2** |
| 5 | Distance checks both inputs first | **Checked, fine.** Empty, blank, no-break space and null: 0 requests, and the error names `fromAddress` or `toAddress`. If both are empty, only `fromAddress` is named. An address that can't be resolved is called "the first/second address" with its text |
| 6 | Access-address fallback keeps the 404 | **Checked, fine.** After a 404, a second failure (500, 401, 429, HTML, `null`, timeout, unreachable) still says "No address has the id …". An existing test fails when that text is removed |
| 7 | Invariant culture, tests under `da-DK` | Code **checked, fine** (URLs and messages run under `da-DK`). Tests: **F4** |
| 8 | Versions, description, `mcp-name` | **F5** for `mcp-name:`. The rest is fine: csproj, both `server.json` versions and `serverInfo.version` (read over stdio) are `0.1.0-beta`; the description has 76 characters, but no test checks the limit |
| 9 | README | **Checked, fine.** `mcpServers` is used; no user documentation mentions `appsettings.json`; the release workflow packs into `artifacts` on a fresh runner, and there are no manual pack steps. Related: F8 |

## Lessons missing from `checklist.md`

None of the nine is fully covered. Lessons 5 and 7 are partly there (errors name the parameter; invariant culture).

| # | Section | Proposed line |
|---|---|---|
| 1 | Errors | A 200 with HTML, an empty body, `null` or the wrong JSON shape is an error in every tool, never a success or an empty result. |
| 2 | Errors | A duplicate JSON property, a lone `\uD800` or a non-string value in a field we read is an `Error`, never a silent success or an exception; tests cover objects, list items and error bodies. |
| 3 | Formatting and data | Reverse geocoding checks the distance to the address it got: a point whose nearest Danish address is over the limit (Malmö, Flensburg, Gothenburg) is an error. |
| 4 | Configuration and startup | The API key is normalized once at startup (whitespace, line breaks, `Bearer `, non-ASCII); each correction or unusable key logs a warning that never contains the key. |
| 5 | Errors | A tool with several inputs checks all of them before the first request. |
| 6 | Errors | An id unknown as an address is tried as an access address; if that fails too, the error still says the address was not found. |
| 7 | Tests | Culture-sensitive tests (URLs and messages with numbers) also run under `da-DK`; CI's locale hides the bug. |
| 8 | Build and repository | The csproj version, both `server.json` versions and `serverInfo.version` agree; the `server.json` description is at most 100 characters; the README has the `mcp-name:` line with the `server.json` name. |
| 9 | Build and repository | The README's Claude Desktop example uses `mcpServers`; no user documentation says `appsettings.json` works; publishing steps pack into a clean folder. |

One more, from F1:

| Section | Proposed line |
|---|---|
| Errors | Reading a response body can throw too: an unknown charset in `Content-Type` raises `InvalidOperationException`. |

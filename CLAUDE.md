# CLAUDE.md

Guidance for Claude Code (and other AI coding assistants) working in this repository.

## What this is

A .NET 11 MCP server (stdio transport) that gives AI assistants reliable data about Danish addresses, backed by
DanskAdresseAPI (DAWA-compatible, https://api.danskadresseapi.dk/dawa/). See README.md for tools,
`docs/setup-guide.md` for configuration, `docs/architecture.md` for the full design, and `docs/decision-records/`
for the reasons behind the rules below.

## Commands

- Build: `dotnet build`
- Test: `dotnet test`
- Run: `dotnet run --project src/DanskAdresseMcp` (needs `DkOpenData__DanskAdresseApi__ApiKey`)
- Try the tools: `npx @modelcontextprotocol/inspector dotnet run --project src/DanskAdresseMcp`
- Format: `dotnet format`. The Husky.Net pre-commit hook (`.husky/task-runner.json`) runs gitleaks and
  `dotnet format --verify-no-changes` on staged files. Never bypass it with `--no-verify`; fix the cause instead.
- Check for shortcuts: `dotnet slopwatch analyze -d . --fail-on warning` (Slopwatch; CI and a Claude Code hook in
  `.claude/settings.json` run it).

## Architecture

```
Tools/        MCP tools: validate input, word errors for the model, shape output, apply the tool timeout
Addresses/    domain logic (lookup, resolve, reverse, distance) returning Result<T>; knows nothing about MCP
Dawa/         DawaClient (the ONLY class that does HTTP to DAWA) + typed DTOs for DAWA JSON
Common/       Result<T>/Error, Geo (haversine, Denmark bounding box)
Options.cs    the settings classes (Options pattern)
ServiceCollectionExtensions.cs  AddDanskAdresseMcp: options, the DAWA HttpClient with resilience, services
Program.cs    host, logging, DI, MCP registration
```

- **Dependencies point down only**: Tools → Addresses → Dawa → Common. Nothing below Tools references
  ModelContextProtocol, tool names or tool parameter names.
- **Errors are values, not exceptions.** Services return `Result<T>` with an `Error(ErrorKind, Message)`.
  Tools turn a failed result into `CallToolResult { IsError = true }` with a message that says how to fix it
  (e.g. "use SearchAddresses to find the id"). Only caller cancellation is thrown.
- **Tools return our own output model** (`Addresses/Address.cs` etc.), serialized with `Json.Options`.
  Never pass raw DAWA JSON through to the model.
- **DAWA JSON is parsed into typed DTOs** (`Dawa/DawaDtos.cs`) with `System.Text.Json`. No `JsonNode` walking.
  DAWA coordinates are `[longitude, latitude]` (x, y); that mapping exists in exactly one place.
- **HTTP resilience** comes from `AddStandardResilienceHandler()` on the DawaClient HttpClient. Each tool call also
  has one overall deadline (`ServerOptions.ToolTimeout`), applied in the tool layer.
- Configuration comes from `IOptions<T>`, never from `Environment.GetEnvironmentVariable`.

## Conventions

- **stdout is the MCP protocol channel.** Never write to `Console.Out`; all logging goes to stderr.
- `[Description]` texts on tools are prompts for the model: say what the tool returns, its limits, and when to use it.
- Format numbers in URLs and messages with the invariant culture.
- JSON output keeps æ/ø/å readable (`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`).
- Comments explain *why* in one or two lines. No review history in comments; that belongs in commit messages.
- A change that users notice gets one line under `Unreleased` in CHANGELOG.md. Changing or removing a tool, parameter,
  output field or environment variable is breaking: list it under **Breaking** with what clients must change.
- Don't add code for features that don't exist yet (no unused helpers, no "for later" abstractions).
- Never silence Slopwatch to get past it: fix the code, or add a `// slopwatch-ignore: SWnnn <justification>` comment on
  the line above the finding, which is reviewed like code. That comment isn't in Slopwatch's documentation (found in
  the tool, tested with 0.5.0); the repository currently has no suppressions. `.slopwatch/baseline.json` stays empty: never run
  `--update-baseline`.

## Tests

- xUnit v3 in `tests/DanskAdresseMcp.Tests`. No test calls a real API: HTTP goes through `FakeHttpHandler`.
- Happy paths use the recorded real responses in `Fixtures/` (see its README). Hand-written JSON only for edge cases.
  Expected values come from reading the fixture or an independent calculation, never from running the code.
- Generic HTTP failure handling (status codes, bad JSON, timeouts, unreachable) is tested ONCE, on `DawaClient`.
  Per tool: input validation, one error path, one happy path.
- Aim for roughly as many lines of tests as of production code; prefer `[Theory]` over many near-identical facts.
- Never commit an API key or personal data in a fixture or test, including residential addresses (an address with a
  door, or any address that identifies someone's home). Public buildings, such as Københavns Rådhus, are fine.

## Adding a tool

1. Add the DTOs and client call in `Dawa/` (or a new client folder for a new API, following the DawaClient pattern).
2. Add the domain method returning `Result<T>`.
3. Add the tool method in `Tools/`, register new tool classes with `.WithTools<T>()` in `Program.cs`.
4. Document it in README.md (tool table), `.mcp/server.json` and `docs/setup-guide.md` (new environment variables),
   and under `Unreleased` in CHANGELOG.md. A new dependency or design choice gets an ADR in `docs/decision-records/`.
5. Add tests as described above.

## Milestone workflow

New features are built in milestones by separate chats (developer, reviewer, tester) that hand over through
`docs/handover/`; `docs/handover/README.md` describes the roles, steps and file names, `docs/PROGRESS.md` the state.
As the developer:

- **Plan first.** Read the brief and the code, write `docs/handover/<id>-plan.md` (phases, files, tests, open
  questions), and stop until Denys approves it. Where his answers differ from the plan text, they win.
- **Each phase:** `dotnet build` and `dotnet test` clean, then one local commit named after the phase. Remove each
  new rule once on purpose and see its test fail. Do not start the next phase while a test fails.
- **Never push, open a pull request or merge.** Denys does that after the review and the manual test.
- **End of the milestone:** write `docs/handover/<id>-done.md` and stop with this block, doing nothing else until
  Denys answers:

```
🔔 REVIEW NEEDED: <id> — <title>

✅ Done: <3-6 bullets per phase>
📝 Commits: <one line per phase: name and short hash>
🧪 Tests: <number> passed, <number> failed (must be 0); Slopwatch clean
⚠️ Risks / decisions to check: <anything that differs from the plan, or "none">
🖥️ Manual checks in Claude Desktop: <8-15 checks, each a prompt to send and the expected tool result>
   1. "<prompt>" → expected: <tool called, key values in the result>
📂 Main files changed: <short list>
```

- **Stop early with the same block, titled `🔔 REVIEW NEEDED: before …`,** before you: add a NuGet package that
  the plan doesn't name; change a tool's name, parameters or output shape outside the plan; change CI,
  `.husky/`, `.claude/`, `.gitignore` or `dotnet-tools.json`; delete files or more than ~200 lines of code;
  deviate from the brief, the plan or a decision record; or miss a decision.
- **Fixes after a review:** one row per finding in `docs/handover/<id>-fixes.md`: what changed, the test, and
  whether that test failed before the fix.
- Nothing in `docs/handover/` may contain local paths, machine or network names, keys or personal data: the
  repository is public.

## Code review

- Review a PR with `/pr-review <PR number>` (or `/pr-review` for the current branch against `main`): the project
  skill in `.claude/skills/pr-review/` checks bugs, the rules in its `checklist.md`, tests and docs. Findings stay in
  the terminal. Then post the ones you agree with using `/post-review <PR number> [except …]`
  (`.claude/commands/post-review.md`). Every posted comment starts with "🤖 Claude Code review", so readers can tell
  AI findings from the author's replies.
- When a review finds a new kind of problem, add one line to `.claude/skills/pr-review/checklist.md`.

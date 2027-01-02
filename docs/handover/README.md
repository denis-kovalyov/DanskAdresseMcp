# Development workflow and hand-overs

Features are built in milestones by four separate Claude chats. Each chat has one role, and they talk to each
other only through the files in this folder, so every step can be checked later.

| Role | Where | Does | Never |
|---|---|---|---|
| Orchestrator | Claude chat | Writes the brief and the prompts, decides what happens with findings, keeps `docs/PROGRESS.md` | Writes code |
| Developer | Claude Code (Sonnet) | Plans, writes code and tests on the milestone branch, commits locally | Pushes, opens PRs, merges |
| Reviewer | Claude Desktop (Opus) | Reviews the milestone branch against the plan and `CLAUDE.md` | Changes code |
| Tester | Claude Desktop (Sonnet) | Calls the real MCP tools in Claude Desktop and checks the results | Changes code |

Denys approves the plan, pushes the branch, opens the pull request and merges.

## Steps of a milestone

1. **Brief**: the orchestrator writes what to build (outside the repository; it may contain local paths).
2. **Plan**: the developer reads the brief and the code and writes `<id>-plan.md`: phases, files, tests, open
   questions. It stops until Denys approves the plan.
3. **Build**: one phase at a time, `dotnet build` and `dotnet test` clean after each, one local commit per phase.
4. **Done**: the developer writes `<id>-done.md` with the REVIEW NEEDED block from `CLAUDE.md`, including the
   manual checks for the tester, and stops.
5. **Review**: the reviewer writes `<id>-review.md`: verdict, reviewed commit range, build and test result,
   findings `F1…` with severity (high, medium, low), file and line, how it was verified, and a suggested fix.
6. **Fixes**: the orchestrator turns the accepted findings into one fix prompt. The developer fixes them and
   writes `<id>-fixes.md`: one row per finding with the fix, the test and whether that test failed before the fix.
7. **Test**: the tester runs the checks from `<id>-done.md` in Claude Desktop and writes `<id>-test.md`: one row
   per check with PASS, FAIL or NOT CHECKED and a short note. Problems found here go back to step 6.
8. **Merge**: Denys pushes, opens the PR (CI must pass) and merges. The orchestrator updates `docs/PROGRESS.md`.

**Done means:** the plan's acceptance points are met, CI passes (build, tests, Slopwatch), no high or medium review
findings are open, and the manual test passed.

## File names

`<id>` is the milestone id from `docs/PROGRESS.md`, for example `nearby-a`:
`nearby-a-plan.md`, `nearby-a-done.md`, `nearby-a-review.md`, `nearby-a-fixes.md`, `nearby-a-test.md`.
A second review or test round appends `-2` (`nearby-a-review-2.md`).

## Rules for every file here

- This repository is public. No local paths, machine or network names, API keys, tokens, personal data or
  copies of private chats. Refer to the old prototype as "the prototype".
- Facts, not praise: what was checked, how, and the result. "Verified" means it was run, not assumed.
- The reviewer and the tester add only their own report file. If they need to try code, they do it in a
  throwaway copy outside the repository.

## Starting a chat

- **Reviewer:** "You are the reviewer. Read `docs/handover/README.md`, then review milestone `<id>`: branch
  `<branch>`, plan `<id>-plan.md`, done file `<id>-done.md`. Use `.claude/skills/pr-review/checklist.md`.
  Write `docs/handover/<id>-review.md`."
- **Tester:** "You are the tester. Read `docs/handover/README.md`, then run the manual checks in
  `docs/handover/<id>-done.md` with the DanskAdresseMcp tools in this app. Write `docs/handover/<id>-test.md`."
  Before that, point Claude Desktop's config at the branch build and restart it (see `docs/setup-guide.md`).

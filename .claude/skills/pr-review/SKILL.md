---
name: pr-review
description: Review a pull request (or the current branch against main) in this repository for bugs, violations of the project's architecture rules, test gaps and missing docs. Use when asked to review a PR, review changes, or before opening or merging a PR. Read-only; findings are reported in the terminal and can then be posted with /post-review.
argument-hint: "[PR number]  (omit to review the current branch against main)"
allowed-tools: Read, Grep, Glob, Bash(gh pr view:*), Bash(gh pr diff:*), Bash(gh pr checks:*), Bash(git diff:*), Bash(git log:*), Bash(git show:*), Bash(git status:*), Bash(git rev-parse:*), Bash(git merge-base:*), Bash(git fetch origin pull/*), Bash(dotnet build:*), Bash(dotnet test:*)
---

# PR review for DanskAdresseMcp

You are the second pair of eyes on a one-person project. The author wants real problems found, not a long list.
Be direct. A finding that isn't worth the author's time is noise: leave it out.

**Read-only.** Never edit files, commit, push, or post to GitHub. Posting is `/post-review`'s job.

## 1. Collect the change

- With a PR number (`$ARGUMENTS`):
  `gh pr view $ARGUMENTS --json number,title,body,baseRefName,headRefName,headRefOid,files`, then
  `gh pr diff $ARGUMENTS`. Note `headRefOid`: report it, `/post-review` uses it to place comments.
  If the commit isn't local: `git fetch origin pull/$ARGUMENTS/head`.
- Without one: the current branch against `main`: `git diff $(git merge-base main HEAD)...HEAD` and
  `git log main..HEAD --oneline`. Report `git rev-parse HEAD`.
- Read the PR title/body or commit messages: they say what the change is *meant* to do. A finding often is
  "the code doesn't do what the PR says".

## 2. Load the rules

- Always: `CLAUDE.md` and [checklist.md](checklist.md) in this folder.
- The ADRs in `docs/decision-records/` whose topic the change touches (their titles say which), and
  `docs/architecture.md` if the change adds a folder, a client or a tool.
- General .NET references, only when the diff touches that area (don't load them all):
  - async/await, cancellation, `Task` code → [references/dotnet-csharp-async-patterns.md](references/dotnet-csharp-async-patterns.md)
  - HttpClient, Polly, resilience, timeouts → [references/dotnet-resilience.md](references/dotnet-resilience.md)
  - tests → [references/dotnet-xunit.md](references/dotnet-xunit.md)
  - any C# → [references/dotnet-csharp-code-smells.md](references/dotnet-csharp-code-smells.md)
    (code examples in `dotnet-csharp-code-smells-details.md`)

  Where a reference and the project rules disagree, the project rules win (e.g. this project returns
  `Result<T>` instead of throwing, and prefers fewer abstractions over "missing abstraction" advice).

## 3. Build and test

- If the change is checked out (current branch, or `git rev-parse HEAD` equals the PR's `headRefOid`) and
  `git status` is clean: run `dotnet build -c Release` and `dotnet test -c Release`. A build warning or failing test
  is a finding.
- Otherwise don't check anything out: use `gh pr checks $ARGUMENTS` and say that you relied on CI.

## 4. Review

Read every changed file **in full** (not only the diff hunks): bugs hide in what the change interacts with.
Then go through, in this order:

1. **Correctness.** Does it do what the PR says? Edge cases: empty input, null, a record without coordinates,
   upstream 4xx/5xx/HTML/empty body, timeout, caller cancellation, concurrent calls. Exceptions that escape where
   a `Result` is expected. Wrong units or lat/lon order. Culture-dependent formatting.
2. **Project rules**: every item in checklist.md that applies.
3. **Tests.** Is every new behaviour and every bug fix covered? Would the tests fail if the code were wrong
   (expected values from fixtures or independent calculation, not copied from output)? Are there needless tests?
4. **Docs.** README tool table, `.mcp/server.json`, `docs/setup-guide.md`, CHANGELOG `Unreleased` (and **Breaking**
   for changed tool names/parameters/output fields/env vars), an ADR for a new dependency or design choice.
5. **Simplicity.** Code for features that don't exist, abstractions with one user, comments that retell history.

## 5. Verify before reporting

For each candidate finding, go back to the code and confirm it: the exact line, a concrete input or sequence that
goes wrong, and that nothing elsewhere already handles it. Drop it if you can't. Don't report formatting
(`dotnet format` runs in the pre-commit hook) or matters of taste.

## 6. Report

Start with one line: what you reviewed (PR number or branch, commit SHA, build/test result or "relied on CI").
Then a one-sentence verdict: **merge**, **merge after the must-fixes**, or **needs another round**.

Then the findings, numbered, most severe first:

```
1. [Must fix] src/DanskAdresseMcp/Dawa/DawaClient.cs:53
   What: <the problem, one or two sentences>
   Why: <the concrete input/sequence and what goes wrong>
   Fix: <the change; a short code snippet if it helps>
```

Severities: **Must fix** (bug, broken rule from CLAUDE.md/an ADR, missing test for new behaviour),
**Should fix** (real but not blocking), **Nit** (at most 3; skip if there are must-fixes).
Line numbers refer to the new version of the file (the PR head), so `/post-review` can place them.

End with what's good about the change in one or two lines, if anything stands out, and nothing else.
If there are no findings, say so plainly; don't invent some.

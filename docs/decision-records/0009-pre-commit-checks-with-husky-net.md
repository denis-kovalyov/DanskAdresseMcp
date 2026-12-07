# 0009. Pre-commit checks with Husky.Net

- Status: Accepted
- Date: 2026-12-07

## Context

The server needs an API key, and a key that reaches a pushed commit has to be revoked: a CI scan finds it only after
it is public. Formatting problems found by CI cost a push and a fix-up commit. Git hooks catch both before the commit,
but hooks are not versioned with the repository unless something installs them in each clone. A plain
`core.hooksPath` folder needs a manual command per clone; Husky (npm) would add Node.js to a .NET-only repository.

## Decision

We will use [Husky.Net](https://alirezanet.github.io/Husky.Net/), installed as a local dotnet tool
(`dotnet-tools.json`). A target in `DanskAdresseMcp.csproj` runs `dotnet tool restore` and `dotnet husky install` on
restore, so every clone gets the hooks on its first build. The pre-commit hook runs the tasks in
`.husky/task-runner.json`:

- `secret-scan`: `gitleaks git --pre-commit --staged` on the staged changes.
- `dotnet-format`: `dotnet format --verify-no-changes` on the staged `.cs` files only. It checks and does not fix, so
  partially staged files are never re-staged behind the author's back.

CI runs the same checks on every push and pull request (gitleaks over all new commits, `dotnet format` over the whole
solution) and sets `HUSKY=0` so restore does not install hooks there.

## Consequences

- Hooks install themselves; new tasks are added in `task-runner.json`, not in shell scripts.
- Contributors need gitleaks installed (`winget install gitleaks`, `brew install gitleaks`); without it the hook
  stops the commit and says how to install it.
- A commit with `.cs` changes takes a few seconds longer while `dotnet format` loads the solution.
- False positives go into `.gitleaks.toml` as an allowlist entry for that exact value, never a broad pattern such as
  every UUID: an API key can look like one.
- Hooks can still be skipped with `--no-verify`, so CI remains the place where both checks are enforced.

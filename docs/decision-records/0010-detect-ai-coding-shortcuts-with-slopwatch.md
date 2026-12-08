# 0010. Detect AI coding shortcuts with Slopwatch

- Status: Accepted
- Date: 2026-12-08

## Context

Most code in this repository is generated with Claude Code. Shortcuts that make a build or a test pass without fixing
the problem, such as skipped tests, empty catch blocks or suppressed warnings, can pass the build and review unnoticed.

## Decision

We will use [Slopwatch](https://github.com/Aaronontheweb/dotnet-slopwatch) 0.5.0, installed as a local dotnet tool
(`dotnet-tools.json`) with `rollForward`, because it targets .NET 8 and we only have the .NET 11 SDK.

- CI runs it in the `build-and-test` job and fails on warnings.
- A PostToolUse hook in `.claude/settings.json` runs it after each file edit by Claude Code.
- A legitimate finding gets a `// slopwatch-ignore: SWnnn <justification>` comment on the line above it, which
  covers only that line and the next, not the whole file as a `.slopwatch/config.json` entry would. The comment isn't
  in Slopwatch's documentation; it was found in the tool and tested with 0.5.0. The repository currently has no
  suppressions: the one finding, a `Task.Delay` in the test fake, was replaced by a `TaskCompletionSource`. We do not baseline
  findings. Slopwatch refuses to analyze without a baseline file, so we commit an empty `.slopwatch/baseline.json`.

## Consequences

- The hook only checks the files `git status` lists. It misses files in a new, untracked folder, where `git status`
  shows only the folder, unless the clone sets `git config status.showUntrackedFiles all`. It also misses edits made
  outside Claude Code's edit tools. CI analyzes the whole repository and is the enforcement: a finding is merged only
  with a visible suppression.
- There is one more tool to update. It is a 0.x project with a single maintainer, so the version is pinned.
- False positives have to be suppressed with a reason.
- `.slopwatch/baseline.json` must stay empty: `--update-baseline` would hide findings without a justification, so
  review has to catch changes to it.

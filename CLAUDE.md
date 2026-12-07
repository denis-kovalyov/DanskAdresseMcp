# CLAUDE.md

Guidance for Claude Code (and other AI coding assistants) working in this repository.

## What this is

A .NET MCP server (stdio transport) that exposes Danish address tools to AI assistants.
See README.md for the tool list and configuration.

## Code review

- Review a PR with the built-in `/code-review <PR number>` (findings stay in the terminal), then post the ones you
  agree with using `/post-review <PR number> [except …]` (`.claude/commands/post-review.md`). Every posted comment
  starts with "🤖 Claude Code review", so readers can tell AI findings from the author's replies.

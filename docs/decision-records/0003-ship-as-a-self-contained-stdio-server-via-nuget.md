# 0003. Ship as a self-contained stdio server via NuGet

- Status: Accepted
- Date: 2026-12-07

## Context

MCP clients such as Claude Desktop, Claude Code, VS Code and Visual Studio start local servers as child processes and
talk JSON-RPC over stdin/stdout. Users should be able to add the server with a few lines of config, without cloning
the repository or installing a matching .NET runtime. .NET 10 added `dnx`, which downloads and runs a NuGet tool
package in one step, and NuGet has an `McpServer` package type that the MCP Registry understands.

## Decision

We will use the stdio transport and publish the server to NuGet.org as an `McpServer` tool package: self-contained and
single-file, one package per runtime identifier plus a pointer package. Clients run it with
`dnx DanskAdresseMcp@<version> --yes`. `.mcp/server.json` describes it for the MCP Registry. A tag `v*` triggers the
release workflow.

## Consequences

- stdout is reserved for protocol messages: all logging goes to stderr, and no code may write to `Console.Out`.
- Users need the `dnx` launcher (.NET 10 SDK or later) but no runtime of their own; packages are larger because each
  carries the runtime.
- The version lives in three places (`<Version>` in the project file, both `version` fields in `server.json`); a test
  checks they match.
- There is no HTTP transport, so the server cannot be hosted remotely without further work.
- CI packs every runtime and smoke-tests the linux-x64, osx-arm64 and win-x64 packages (start, MCP `initialize`);
  releases are made only from tags on `main`.

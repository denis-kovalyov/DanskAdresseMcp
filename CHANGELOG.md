# Changelog

High-level changes per released version of DanskAdresseMcp. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

A change is **breaking** when an MCP client or its configuration has to change: a tool, parameter or output field is
removed or renamed, its meaning or type changes, or an environment variable is renamed or becomes required. Breaking
changes are listed first, under **Breaking**, with what to do about them.

## [Unreleased]

### Added

- `distanceMeters` in the `FindAddressByCoordinates` result: the distance from the coordinate to the returned address.
- The `mcp-name:` line in the README, which the MCP Registry needs to verify the NuGet package.

### Fixed

- `GetDistanceByAddresses` with two empty addresses names both parameters, not only the first.
- The server no longer reads `appsettings.json` from the folder the client starts it in, so a broken or unrelated file
  there can't stop it. Settings come from environment variables (and command-line arguments).
- A missing or wrongly typed tool argument gives an error that names it, instead of "An error occurred invoking …".
- A response that names an unknown charset (e.g. `windows-1252`) no longer fails the tool call with a generic error;
  bodies are read as UTF-8.
- A damaged API key (line breaks, spaces, a repeated `Bearer` prefix, non-ASCII characters) is cleaned up or not sent,
  with a startup warning for each problem, instead of failing calls with a misleading error.
- A response with a duplicated JSON property is an error (a single bad search result is skipped), instead of using the
  last value.

## [0.1.0-beta] - 2026-12-08

First public version.

### Added

- Tools `SearchAddresses`, `GetAddress`, `FindAddressByCoordinates` and `GetDistanceByAddresses`, backed by
  DanskAdresseAPI (DAWA-compatible).
- Configuration through `DkOpenData__DanskAdresseApi__ApiKey` (required) and `DanskAdresseMcp__ToolTimeoutSeconds`.
- NuGet package that runs with `dnx`, and MCP Registry metadata in `.mcp/server.json`.
- A tool error that says when DanskAdresseAPI's rate limit or the API key's quota is reached (HTTP 429), instead of
  a generic error or a timeout.
- Setup guide: run from source with the built executable instead of `dotnet run`, and the optional `LocalMcp`
  build configuration.

[Unreleased]: https://github.com/denis-kovalyov/DanskAdresseMcp/compare/v0.1.0-beta...HEAD
[0.1.0-beta]: https://github.com/denis-kovalyov/DanskAdresseMcp/releases/tag/v0.1.0-beta

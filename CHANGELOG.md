# Changelog

High-level changes per released version of DanskAdresseMcp. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

A change is **breaking** when an MCP client or its configuration has to change: a tool, parameter or output field is
removed or renamed, its meaning or type changes, or an environment variable is renamed or becomes required. Breaking
changes are listed first, under **Breaking**, with what to do about them.

## [Unreleased]

## [0.1.0-beta] - unreleased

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

# DanskAdresseMcp

<!-- mcp-name: io.github.denis-kovalyov/DanskAdresseMcp -->

An MCP server that gives AI assistants reliable data about Danish addresses: search, address details, reverse
geocoding and straight-line distances. It is backed by [DanskAdresseAPI](https://danskadresseapi.dk)
(DAWA-compatible) and built with .NET 11 and the [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk).

## Tools

| Tool | Parameters | Returns |
|---|---|---|
| `SearchAddresses` | `query`, `maxResults` (1–20, default 5) | Addresses matching free text (autocomplete), e.g. `Rådhuspladsen 1`, with their ids |
| `GetAddress` | `id` | One address by id (UUID): text, postcode, city, municipality code and name, coordinates. Accepts address ids from `SearchAddresses` and access-address ids from `FindAddressByCoordinates` |
| `FindAddressByCoordinates` | `latitude`, `longitude` | The nearest access address (building entrance) to a WGS84 coordinate in Denmark; with `distanceMeters` from the coordinate to it; a point up to 3 km across the border gets the nearest Danish address. An error if none is within 3 km or the coordinates look swapped |
| `GetDistanceByAddresses` | `fromAddress`, `toAddress` | Straight-line (great-circle) distance in meters and kilometers between two addresses, each an id or free text, plus the resolved addresses. Not a route distance |

Every address in a result has `id`, `kind` (`address` or `accessAddress`), `text`, `postcode`, `city`,
`municipalityCode`, `municipalityName` (empty for search and free-text results), `latitude` and `longitude`.
Errors come back as tool errors with a hint on how to fix the call.

## Quick start

You need a [DanskAdresseAPI key](https://danskadresseapi.dk/dashboard/noegler) and the `dnx` command from the .NET 10
SDK or later. In Claude Desktop (Settings → Developer → Edit Config), add:

```json
{
  "mcpServers": {
    "dansk-adresse": {
      "command": "dnx",
      "args": ["DanskAdresseMcp@0.1.0-beta", "--yes"],
      "env": {
        "DkOpenData__DanskAdresseApi__ApiKey": "<your key>"
      }
    }
  }
}
```

The [setup guide](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/docs/setup-guide.md) covers all settings,
VS Code, Visual Studio, running from source, and troubleshooting.

## Documentation

<!-- Absolute links: this README is also the NuGet package page, where relative links break. -->

- [Setup guide](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/docs/setup-guide.md): API key, settings, client configuration
- [Architecture](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/docs/architecture.md): layers, request flow, errors, packaging
- [Decision records](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/docs/decision-records/README.md): why it is built this way
- [Changelog](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/CHANGELOG.md): versions and breaking changes

## Development

Needs the .NET 11 SDK and [gitleaks](https://github.com/gitleaks/gitleaks) (`winget install gitleaks` or
`brew install gitleaks`).

The first restore or build installs Git hooks with [Husky.Net](https://alirezanet.github.io/Husky.Net/). Before each
commit they scan the staged changes for secrets (gitleaks) and check the formatting of staged `.cs` files
(`dotnet format --verify-no-changes`); fix formatting with `dotnet format`. CI runs the same checks.
CI also runs [Slopwatch](https://github.com/Aaronontheweb/dotnet-slopwatch), which flags shortcuts such as skipped
tests or empty catch blocks.

```sh
dotnet build
dotnet test
dotnet run --project src/DanskAdresseMcp          # needs DkOpenData__DanskAdresseApi__ApiKey
npx @modelcontextprotocol/inspector dotnet run --project src/DanskAdresseMcp   # try the tools in a browser
```

No test calls a real API: HTTP goes through a fake handler, and happy paths use recorded real responses in
`tests/DanskAdresseMcp.Tests/Fixtures`. [CLAUDE.md](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/CLAUDE.md)
lists the rules and conventions for contributors and AI assistants.

## Publishing

1. Set the same version in `<Version>` in `src/DanskAdresseMcp/DanskAdresseMcp.csproj` and in both `version` fields of
   `src/DanskAdresseMcp/.mcp/server.json` (a test checks they match), and in the examples in this README and `docs/setup-guide.md`.
2. In `CHANGELOG.md`, move the `Unreleased` entries under a heading for the new version with today's
   date, and list any breaking changes first.
3. Commit, then tag and push the tag. The tag must be `v` followed by the csproj `<Version>`, e.g. `v0.1.0-beta`
   (`git tag v0.1.0-beta && git push origin v0.1.0-beta`); the release workflow stops if they differ.
   Tag a commit on `main`: the release workflow stops for a tag that isn't on `main`.
4. The release workflow tests, packs the server (one package per platform plus a pointer package) and smoke-tests the
   packages with the same workflow as CI. It then pushes the packages from that same run to NuGet.org, the run in which
   the linux-x64, osx-arm64 and win-x64 packages passed the smoke test; the other platform packages are packed but not
   started in CI.
   It publishes with nuget.org Trusted Publishing (no stored API key): the nuget.org account `denys-kovalov` has a
   Trusted Publishing policy for this repository and `release.yml`. Publishing only runs when the repository variable
   `PUBLISH_TO_NUGET` is `true`; without it, a tag runs every check but pushes nothing. It pushes the platform packages first and the pointer package last,
   so a failed push never publishes a pointer to a missing package; re-running the workflow skips what is already
   published.

## License

[MIT](https://github.com/denis-kovalyov/DanskAdresseMcp/blob/main/LICENSE) © Denys Kovalov

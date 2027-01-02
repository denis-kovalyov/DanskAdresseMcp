# Architecture

DanskAdresseMcp is a small MCP server: a .NET generic host that speaks the Model Context Protocol over stdio and
answers tool calls with data from [DanskAdresseAPI](https://danskadresseapi.dk), a DAWA-compatible address API.
The reasons behind the main choices are in [decision-records](decision-records/README.md).

## Context

```
┌──────────────────┐  stdio (JSON-RPC)  ┌──────────────────┐  HTTPS + Bearer key  ┌────────────────────────┐
│ MCP client       │ ─────────────────▶ │ DanskAdresseMcp  │ ───────────────────▶ │ DanskAdresseAPI        │
│ (Claude Desktop, │ ◀───────────────── │ (this server)    │ ◀─────────────────── │ api.danskadresseapi.dk │
│  VS Code, …)     │   tool results     └──────────────────┘   DAWA JSON          │ /dawa/                 │
└──────────────────┘                     logs → stderr                            └────────────────────────┘
```

The client starts the server as a child process. stdout carries only MCP messages; every log line goes to stderr.

## Layers

```
src/DanskAdresseMcp/
  Tools/        MCP tools: validate input, word errors for the model, shape output, apply the tool timeout
  Addresses/    domain logic (search, lookup, reverse geocoding, distance) returning Result<T>
  Dawa/         DawaClient (the only class that does HTTP) and typed DTOs for DAWA JSON
  Common/       Result<T>/Error, Geo (haversine, Denmark bounding box), JSON output options
  Options.cs    the two settings classes
  ApiKeyStartupWarnings.cs         logs once what was wrong with the API key
  ServiceCollectionExtensions.cs   AddDanskAdresseMcp: binds and validates the settings, registers the client and service
  Program.cs    host, logging, dependency injection, MCP registration
```

Dependencies point down only: **Tools → Addresses → Dawa → Common**. Only `Tools/` and `Program.cs` reference the MCP
SDK; nothing below them knows tool names or tool parameter names.

| Layer | Main types | Responsibility |
|---|---|---|
| Tools | `AddressTools`, `ArgumentErrors` | Tool names and `[Description]` prompts, clamping `maxResults`, the per-call deadline, turning `Result<T>` into `CallToolResult`, adding hints such as "use SearchAddresses" |
| Addresses | `AddressService`, `Address`, `Distance` | Input checks (UUID, coordinate range, inside Denmark, swapped lat/lon), id → address with access-address fallback, free text → best match, distance |
| Dawa | `DawaClient`, `DawaDtos` | Building URLs (invariant culture), HTTP status → `Error`, parsing JSON into typed DTOs, the `[lon, lat]` → latitude/longitude mapping |
| Common | `Result<T>`, `Error`, `ErrorKind`, `Geo`, `Json` | Shared types with no outside dependencies |

## A tool call, step by step

Example: `GetDistanceByAddresses("Rådhuspladsen 1", "<uuid>")`.

1. The MCP SDK deserializes the call and invokes `AddressTools.GetDistanceByAddresses`. If an argument is missing or has
   the wrong type, a call-tool filter (`ArgumentErrors`) returns a tool error that names it (see Errors for the limits).
2. The tool checks that both parameters are non-empty, so the error can name the parameter.
3. `RunAsync` starts a deadline of `ToolTimeoutSeconds` linked to the client's cancellation token.
4. `AddressService.GetDistanceAsync` resolves both inputs in parallel: a UUID goes to `GetByIdAsync` (address, then
   access address on 404), free text to autocomplete with one result.
5. `DawaClient` sends the GETs through the `HttpClient` with the standard resilience handler (retries, circuit
   breaker, per-attempt and total timeouts; retries wait at most 5 s, and a longer `Retry-After` is not retried, see
   ADR 0006). Any failure becomes an `Error`, never an exception.
6. Each DAWA record is mapped to `Address` and its coordinate is checked to be inside Denmark.
7. The service computes the haversine distance and returns `Result<Distance>`.
8. `RunAsync` serializes the value with `Json.Options` (camelCase, æ/ø/å unescaped), or returns
   `IsError = true` with the error message plus a hint on what to do next.

## Errors

| `ErrorKind` | Raised when | What the model is told |
|---|---|---|
| `InvalidInput` | Empty text, not a UUID, invalid or non-Danish coordinate | What is wrong and an example of a valid value |
| `NotFound` | DAWA 404, no autocomplete match, nearest address more than 3 km away | That nothing was found, plus "use SearchAddresses" where that helps |
| `Upstream` | Unreachable API, 401/403 (missing or bad key), other non-2xx (429: rate limit or quota), unexpected body, open circuit breaker or rate-limiter rejection | What the API answered; for 401/403 which environment variable to set; for an open circuit, to try again in a minute |
| `UnusableRecord` | The API answered with a record that can't be read or has no usable coordinate (the only search results, an id's record, or the best match for free text) | Which record is unusable; for free text in `GetDistanceByAddresses`, to use SearchAddresses and pass an id |
| `Timeout` | Resilience timeout or `HttpClient` timeout | That the API did not answer in time, "try again in a minute" |

Expiry of the tool's own deadline is turned into a tool error in `RunAsync`. Only the client's own cancellation is
thrown.

Known limits, both decided by the MCP SDK before any filter runs: a lone surrogate such as `\uD800` in an argument name
or value is answered with JSON-RPC error -32603, and of a duplicated argument the last value wins.

## Configuration

`AddDanskAdresseMcp` binds two sections; environment variables use `__` for `:`. Configuration comes from environment
variables and the command line only: `Program.cs` turns the host defaults off, so no `appsettings.json` is read.

| Setting | Section | Notes |
|---|---|---|
| `DanskAdresseApiOptions.ApiKey` | `DkOpenData:DanskAdresseApi` | Normalized once at startup: whitespace, line breaks and any `Bearer` prefix are removed; a key with non-ASCII characters is not sent. Each correction logs a warning without the key. Missing or unusable key: the server starts, and the API's 401 is explained on each call |
| `ServerOptions.ToolTimeoutSeconds` | `DanskAdresseMcp` | 1–600, default 50; validated at startup |

## Packaging

The project is packed as a NuGet package of type `McpServer` (`PackAsTool`), self-contained and single-file, with one
package per runtime identifier plus a pointer package. Clients run it with `dnx DanskAdresseMcp@<version>`, so users need
the `dnx` launcher from the .NET 10+ SDK but no .NET runtime. `.mcp/server.json`, packed into the package, describes the server and its
environment variables for MCP clients (prepared for the registry,
not published yet; the README's `mcp-name:` line is the registry's ownership proof). Tests keep its versions equal to
`<Version>` in the project file, its name equal to the README line and its description within 100 characters.

## Tests

`tests/DanskAdresseMcp.Tests` (xUnit v3 on Microsoft.Testing.Platform) never calls a real API: `FakeHttpHandler`
replaces the primary HTTP handler. Happy paths use recorded real responses in `Fixtures/`; generic HTTP failures are
tested once, on `DawaClient`; `CompositionTests` builds the real service registrations with only the handler swapped.

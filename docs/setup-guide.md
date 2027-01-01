# Setup guide

How to get an API key, connect DanskAdresseMcp to an MCP client, and check that it works. For the tools themselves
see the [README](../README.md).

## 1. Prerequisites

- The **.NET 10 SDK or later**, for the `dnx` command that downloads and starts the server. The server is
  self-contained, so it does not need a .NET runtime of its own. Check with `dnx --help`.
- A **DanskAdresseAPI key**. Create an account and a key at https://danskadresseapi.dk/dashboard/noegler.

## 2. Settings

The server reads its settings from environment variables, which the MCP client sets in the server's `env` block.

| Environment variable | Required | Description |
|---|---|---|
| `DkOpenData__DanskAdresseApi__ApiKey` | yes | The API key. Spaces, line breaks and a pasted `Bearer` prefix are removed, with a warning in the server log. A key with non-ASCII characters is not sent |
| `DanskAdresseMcp__ToolTimeoutSeconds` | no | Time limit for one tool call, 1–600 seconds (default 50). Keep it below your client's own limit; a value outside the range stops the server at startup |

Without a key the server still starts, logs a warning, and every tool call explains that the key is missing.

## 3. Connect a client

The examples use version `0.1.0-beta`; replace it with the version you want from
[NuGet](https://www.nuget.org/packages/DanskAdresseMcp). `--yes` lets `dnx` download the package without asking.

### Claude Desktop

Open the config with Settings → Developer → Edit Config, and add the server. Put the key in the server's `env` block:
Claude Desktop does not pass your other environment variables on to the server.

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

Quit Claude Desktop completely (also from the tray icon) and start it again to load the change.

### VS Code and Visual Studio

Create `.vscode/mcp.json` in your workspace (VS Code) or `.mcp.json` next to your solution (Visual Studio). The key is
asked for once and stored by the editor, not in the file.

```json
{
  "inputs": [
    {
      "type": "promptString",
      "id": "danskadresse-api-key",
      "description": "DanskAdresseAPI key",
      "password": true
    }
  ],
  "servers": {
    "DanskAdresseMcp": {
      "type": "stdio",
      "command": "dnx",
      "args": ["DanskAdresseMcp@0.1.0-beta", "--yes"],
      "env": {
        "DkOpenData__DanskAdresseApi__ApiKey": "${input:danskadresse-api-key}"
      }
    }
  }
}
```

### From source

Clone the repository, install the .NET 11 SDK, build once with `dotnet build -c Release`, and use the built
executable as `"command"` (no `args`) in any of the configs above:

| OS | `"command"` |
|---|---|
| Windows | `<path to repo>\src\DanskAdresseMcp\bin\Release\net11.0\win-x64\DanskAdresseMcp.exe` |
| macOS (Apple silicon) | `<path to repo>/src/DanskAdresseMcp/bin/Release/net11.0/osx-arm64/DanskAdresseMcp` |
| Linux | `<path to repo>/src/DanskAdresseMcp/bin/Release/net11.0/linux-x64/DanskAdresseMcp` |

In a JSON config, write each `\` in a Windows path as `\\`.

Don't use `dotnet run` as the command: stdout is the MCP channel, so anything the build prints there before the server
starts breaks the connection. Rebuild after changing the code, with the client stopped.

Optionally, build with the `LocalMcp` configuration (`dotnet build -c LocalMcp`) and point the client at a separate
folder. The build then copies the server there, so a running client doesn't lock the build output while you work.
The copy step lives in `src/DanskAdresseMcp/DanskAdresseMcp.local.targets`, which is git-ignored and imported by the
project if it exists; create it with your own folder:

```xml
<Project>
  <!-- Local only (git-ignored). LocalMcp builds like Release and copies the output to the folder the MCP client runs. -->
  <PropertyGroup Condition="'$(Configuration)' == 'LocalMcp'">
    <Optimize>true</Optimize>
    <McpRunFolder>C:\tools\DanskAdresseMcp</McpRunFolder>
  </PropertyGroup>

  <Target Name="CopyToMcpRunFolder" AfterTargets="Build" Condition="'$(Configuration)' == 'LocalMcp'">
    <ItemGroup>
      <McpRunFiles Include="$(OutDir)**\*" />
    </ItemGroup>
    <Copy SourceFiles="@(McpRunFiles)"
          DestinationFiles="@(McpRunFiles->'$(McpRunFolder)\%(RecursiveDir)%(Filename)%(Extension)')"
          SkipUnchangedFiles="true" Retries="0" ContinueOnError="WarnAndContinue" />
    <Message Importance="high" Text="DanskAdresseMcp copied to $(McpRunFolder)" />
  </Target>
</Project>
```

The client's `"command"` is then `C:\tools\DanskAdresseMcp\DanskAdresseMcp.exe` (or the same folder and
`DanskAdresseMcp` on macOS and Linux). While the client runs the server, the copy fails with a build warning; stop the
client and build again to update it.

## 4. Check that it works

Ask the assistant something like *"How far is Rådhuspladsen 1 in Copenhagen from Rådhuspladsen 2 in Aarhus?"*. It
should call `GetDistanceByAddresses` and answer with a straight-line distance of about 157 km.

To try the tools without an assistant, run the MCP Inspector and call them from the browser:

```sh
npx @modelcontextprotocol/inspector dnx DanskAdresseMcp@0.1.0-beta --yes
```

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| Every tool says the API key is missing or invalid | The key is not in the server's `env` block, or it is wrong. Copy it again from the DanskAdresseAPI dashboard |
| The server does not appear in Claude Desktop | The client was not fully restarted, or you edited a different config file. The Microsoft Store build keeps its config in another folder; open it with Settings → Developer → Edit Config |
| `dnx` is not found | Install the .NET 10 SDK or later, then restart the client so it sees the new `PATH` |
| A tool says DanskAdresseAPI did not answer in time | The API was slow or unavailable. A request gives up after 30 s, retries included. Try again in a minute |
| A tool says it took longer than N s | The whole call (some tools make several requests) went past `DanskAdresseMcp__ToolTimeoutSeconds`. Try again, or raise the setting while staying below the client's limit |
| The server exits right after starting | Usually an invalid `DanskAdresseMcp__ToolTimeoutSeconds`. The client's MCP log shows the server's stderr |
| Building from source fails because `DanskAdresseMcp.exe` is in use | A client is running the server from that build output. Stop the client, or use the `LocalMcp` configuration described under "From source" |

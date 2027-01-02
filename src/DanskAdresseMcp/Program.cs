using System.Reflection;
using DanskAdresseMcp;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Without the defaults, which read appsettings*.json from the working directory: the client chooses that folder, and a
// project's file there must not change or stop the server. Settings come from environment variables and the command line.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
builder.Configuration.AddEnvironmentVariables().AddCommandLine(args);
builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddDanskAdresseMcp(builder.Configuration);

builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "DanskAdresseMcp", Version = ServerVersion() })
    .WithStdioServerTransport()
    .WithTools<AddressTools>()
    .WithArgumentErrors();

var app = builder.Build();

await app.RunAsync();

// The informational version carries a "+<commit>" suffix from SourceLink; clients only need the version.
static string ServerVersion() =>
    typeof(AddressTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        .Split('+')[0] ?? "0.0.0";

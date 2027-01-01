using System.Reflection;
using DanskAdresseMcp;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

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

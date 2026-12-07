using System.Reflection;
using DanskAdresseMcp;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddServerOptions(builder.Configuration)
    .AddDanskAdresse();

builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "DanskAdresseMcp", Version = ServerVersion() })
    .WithStdioServerTransport()
    .WithTools<AddressTools>();

var app = builder.Build();

// Start anyway: the tools then explain the missing key to the model on every call.
if (app.Services.GetRequiredService<IOptions<DanskAdresseApiOptions>>().Value.Key is null)
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("DanskAdresseMcp")
        .LogWarning("No API key set; DanskAdresseAPI will reject requests. Set DkOpenData__DanskAdresseApi__ApiKey.");

await app.RunAsync();

// The informational version carries a "+<commit>" suffix from SourceLink; clients only need the version.
static string ServerVersion() =>
    typeof(AddressTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        .Split('+')[0] ?? "0.0.0";

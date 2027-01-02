using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using DanskAdresseMcp.Dawa;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using static DanskAdresseMcp.Tests.Fixture;

namespace DanskAdresseMcp.Tests.Tools;

/// <summary>Arguments are bound by the MCP SDK before our code runs, so these go through a real client and server.</summary>
public class ArgumentErrorsTests
{
    [Theory]
    [InlineData("GetAddress", """{"id": 5}""", "id must be a string")]
    [InlineData("GetAddress", "{}", "id is missing")]
    [InlineData("FindAddressByCoordinates", """{"latitude": "55,6", "longitude": 12.5}""", "latitude must be a number, with a decimal point")]
    [InlineData("SearchAddresses", """{"query": "x", "maxResults": "x"}""", "maxResults must be a whole number")]
    [InlineData("GetDistanceByAddresses", "{}", "fromAddress is missing; toAddress is missing")]
    public async Task A_bad_argument_is_named_in_the_tool_error(string tool, string arguments, string problem)
    {
        var result = await CallAsync(tool, arguments);

        Assert.True(result.IsError);
        Assert.Equal($"Invalid arguments for {tool}: {problem}.", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    private static async Task<CallToolResult> CallAsync(string tool, string arguments)
    {
        Pipe toServer = new(), toClient = new();
        var services = new ServiceCollection().AddLogging().AddDanskAdresseMcp(new ConfigurationBuilder().Build());
        services.AddHttpClient<DawaClient>()
            .ConfigurePrimaryHttpMessageHandler(() => FakeHttpHandler.Always(HttpStatusCode.InternalServerError, ""));
        services.AddMcpServer()
            .WithStreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream())
            .WithTools<AddressTools>()
            .WithArgumentErrors();
        await using var provider = services.BuildServiceProvider();
        var hosted = provider.GetServices<IHostedService>().ToList();
        foreach (var service in hosted)
            await service.StartAsync(Ct);

        await using var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()), cancellationToken: Ct);
        var values = JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)!;
        var result = await client.CallToolAsync(tool, values, cancellationToken: Ct);

        foreach (var service in hosted)
            await service.StopAsync(Ct);
        return result;
    }
}

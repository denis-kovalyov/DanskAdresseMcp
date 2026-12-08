using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Xml.Linq;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Common;
using DanskAdresseMcp.Dawa;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DanskAdresseMcp.Tests;

/// <summary>The real registrations, with only the primary HTTP handler replaced.</summary>
public class CompositionTests
{
    private const string AddressId = "70865c44-d570-44e7-a6f5-6f7c90add725";

    private static (ServiceProvider Services, FakeHttpHandler Handler) Build(params (string Key, string Value)[] settings) =>
        Build(FakeHttpHandler.Always(HttpStatusCode.OK, Fixture.Read("dawa-address-by-id.json")), settings);

    private static (ServiceProvider Services, FakeHttpHandler Handler) Build(
        FakeHttpHandler handler, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();

        var services = new ServiceCollection()
            .AddLogging()
            .AddServerOptions(configuration)
            .AddDanskAdresse();
        services.AddHttpClient<DawaClient>().ConfigurePrimaryHttpMessageHandler(() => handler);

        return (services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }), handler);
    }

    [Theory]
    [InlineData("secret-key", "secret-key")]
    [InlineData("  Bearer secret-key ", "secret-key")]
    public async Task DawaClient_calls_the_base_url_with_the_bearer_key(string configured, string sent)
    {
        var (services, handler) = Build(("DkOpenData:DanskAdresseApi:ApiKey", configured));
        using var _ = services;

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, TestContext.Current.CancellationToken);

        Assert.True(result.IsOk, result.Error?.Message);
        var request = Assert.Single(handler.Requests);
        Assert.Equal($"https://api.danskadresseapi.dk/dawa/adresser/{AddressId}", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal(sent, request.Headers.Authorization?.Parameter);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task DawaClient_sends_no_authorization_header_without_a_key(string? configured)
    {
        var (services, handler) = Build(configured is null ? [] : [("DkOpenData:DanskAdresseApi:ApiKey", configured)]);
        using var _ = services;

        await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(handler.Requests).Headers.Authorization);
    }

    [Fact]
    public async Task A_429_with_a_long_Retry_After_gives_the_rate_limit_message_before_the_total_timeout()
    {
        var handler = new FakeHttpHandler((_, _) =>
        {
            var response = FakeHttpHandler.Response(HttpStatusCode.TooManyRequests, "");
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3600));
            return Task.FromResult(response);
        });
        var (services, _) = Build(handler);
        using var _ = services;
        var stopwatch = Stopwatch.StartNew();

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, TestContext.Current.CancellationToken);

        // The standard handler retries 3 times; capped at 5 s each, that stays well under its 30 s total timeout.
        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(25));
        Assert.Equal(ErrorKind.Upstream, result.Error!.Kind);
        Assert.Contains("(429): its rate limit or the API key's quota is reached", result.Error.Message);
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public void Options_bind_from_configuration()
    {
        var (services, _) = Build(("DkOpenData:DanskAdresseApi:ApiKey", "k"), ("DanskAdresseMcp:ToolTimeoutSeconds", "7"));
        using var _ = services;

        Assert.Equal("k", services.GetRequiredService<IOptions<DanskAdresseApiOptions>>().Value.Key);
        Assert.Equal(TimeSpan.FromSeconds(7), services.GetRequiredService<IOptions<ServerOptions>>().Value.ToolTimeout);
    }

    [Fact]
    public void ToolTimeout_defaults_to_50_seconds()
    {
        var (services, _) = Build();
        using var _ = services;

        Assert.Equal(50, services.GetRequiredService<IOptions<ServerOptions>>().Value.ToolTimeoutSeconds);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("601")]
    public async Task An_invalid_ToolTimeoutSeconds_fails_validation(string seconds)
    {
        var (services, _) = Build(("DanskAdresseMcp:ToolTimeoutSeconds", seconds));
        await using var _ = services;

        // The host runs the startup validator when it starts; it only checks options registered with ValidateOnStart.
        var ex = await Assert.ThrowsAsync<OptionsValidationException>(
            () => services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken));
        Assert.Contains("DanskAdresseMcp__ToolTimeoutSeconds must be between 1 and 600", ex.Message);
    }

    [Fact]
    public void AddressTools_can_be_created_from_the_container()
    {
        var (services, _) = Build();
        using var _ = services;

        Assert.NotNull(services.GetRequiredService<AddressService>());
        Assert.NotNull(ActivatorUtilities.CreateInstance<AddressTools>(services));
    }

    [Fact]
    public void Csproj_version_matches_both_versions_in_server_json()
    {
        var project = Path.Combine(RepositoryRoot(), "src", "DanskAdresseMcp");
        var version = XDocument.Load(Path.Combine(project, "DanskAdresseMcp.csproj")).Descendants("Version").Single().Value;
        using var server = JsonDocument.Parse(File.ReadAllText(Path.Combine(project, ".mcp", "server.json")));

        Assert.Equal(version, server.RootElement.GetProperty("version").GetString());
        Assert.Equal(version, Assert.Single(server.RootElement.GetProperty("packages").EnumerateArray()).GetProperty("version").GetString());
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "DanskAdresseMcp.slnx")))
                return dir.FullName;
        throw new InvalidOperationException("DanskAdresseMcp.slnx not found above " + AppContext.BaseDirectory);
    }
}

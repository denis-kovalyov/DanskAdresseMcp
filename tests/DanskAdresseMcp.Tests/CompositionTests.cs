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
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using static DanskAdresseMcp.Tests.Fixture;

namespace DanskAdresseMcp.Tests;

/// <summary>The real registrations, with only the primary HTTP handler replaced.</summary>
public class CompositionTests
{
    private static (ServiceProvider Services, FakeHttpHandler Handler) Build(params (string Key, string Value)[] settings) =>
        Build(FakeHttpHandler.Always(HttpStatusCode.OK, Read(AddressJson)), settings);

    private static (ServiceProvider Services, FakeHttpHandler Handler) Build(
        FakeHttpHandler handler, params (string Key, string Value)[] settings) => Build(handler, warnings: [], settings);

    private static (ServiceProvider Services, FakeHttpHandler Handler) Build(
        FakeHttpHandler handler, List<string> warnings, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();

        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(new WarningCollector(warnings)))
            .AddDanskAdresseMcp(configuration);
        services.AddHttpClient<DawaClient>().ConfigurePrimaryHttpMessageHandler(() => handler);

        return (services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }), handler);
    }

    [Fact]
    public async Task DawaClient_calls_the_base_url_with_the_bearer_key()
    {
        var (services, handler) = Build(("DkOpenData:DanskAdresseApi:ApiKey", "secret-key"));
        using var _ = services;

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, Ct);

        Assert.True(result.IsOk, result.Error?.Message);
        var request = Assert.Single(handler.Requests);
        Assert.Equal($"https://api.danskadresseapi.dk/dawa/adresser/{AddressId}", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("secret-key", request.Headers.Authorization?.Parameter);
    }

    private const string Spaces = "Removed spaces or line breaks";
    private const string Prefix = "Removed the 'Bearer' prefix";
    private const string NonAscii = "non-ASCII characters";
    private const string Missing = "No API key set";

    [Theory]
    [InlineData("secret-key", "secret-key")]
    [InlineData("Bearerish-secret", "Bearerish-secret")]
    [InlineData("  secret-key \n", "secret-key", Spaces)]
    [InlineData("secret\r\nkey", "secretkey", Spaces)]
    [InlineData("secret key", "secretkey", Spaces)]
    [InlineData("Bearer secret-key", "secret-key", Prefix)]
    [InlineData("Bearer\tsecret-key", "secret-key", Prefix)]
    [InlineData("Bearer Bearer secret-key", "secret-key", Prefix)]
    [InlineData("bEARER \r\n secret-key", "secret-key", Prefix)]
    [InlineData("  Bearer secret key ", "secretkey", Spaces, Prefix)]
    [InlineData(null, null, Missing)]
    [InlineData("   ", null, Spaces, Missing)]
    [InlineData("Bearer", null, Prefix, Missing)]
    [InlineData("secret-\u00e9", null, NonAscii)]
    [InlineData("secret\u200bkey", null, NonAscii)]
    [InlineData("\u201csecret-key\u201d", null, NonAscii)]
    public async Task The_API_key_is_normalized_once_with_a_warning_for_each_correction(
        string? configured, string? sent, params string[] expected)
    {
        var warnings = new List<string>();
        // Like the real API, reject a request without a key.
        var handler = new FakeHttpHandler((request, _) => Task.FromResult(request.Headers.Authorization is null
            ? FakeHttpHandler.Response(HttpStatusCode.Unauthorized, Read(MissingKeyJson))
            : FakeHttpHandler.Response(HttpStatusCode.OK, Read(AddressJson))));
        var (services, _) = Build(handler, warnings,
            configured is null ? [] : [("DkOpenData:DanskAdresseApi:ApiKey", configured)]);
        using var _ = services;

        foreach (var hosted in services.GetServices<IHostedService>())
            await hosted.StartAsync(Ct);
        var startupWarnings = warnings.ToList();
        var tools = ActivatorUtilities.CreateInstance<AddressTools>(services);
        var result = await tools.GetAddress(AddressId, Ct);
        await tools.GetAddress(AddressId, Ct);

        Assert.All(handler.Requests, r => Assert.Equal(sent, r.Headers.Authorization?.Parameter));
        Assert.Equal(expected.Length, startupWarnings.Count);
        Assert.All(expected.Zip(startupWarnings), pair => Assert.Contains(pair.First, pair.Second));
        Assert.All(startupWarnings, w => Assert.Contains("DkOpenData__DanskAdresseApi__ApiKey", w));
        Assert.All(startupWarnings, w => Assert.DoesNotContain("secret", w));
        Assert.Equal(sent is null, result.IsError ?? false);
        if (sent is null)
            Assert.Contains("DkOpenData__DanskAdresseApi__ApiKey", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    private sealed class WarningCollector(List<string> warnings) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) warnings.Add(formatter(state, exception));
        }

        public void Dispose() { }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_429_with_a_long_Retry_After_is_not_retried(bool asDate)
    {
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(TooManyRequests(asDate
            ? new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddHours(1))
            : new RetryConditionHeaderValue(TimeSpan.FromSeconds(3600)))));
        var (services, _) = Build(handler);
        using var _ = services;
        var stopwatch = Stopwatch.StartNew();

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, Ct);

        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Assert.Equal(ErrorKind.Upstream, result.Error!.Kind);
        Assert.Contains("(429): its rate limit or the API key's quota is reached", result.Error.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_503_with_a_long_Retry_After_is_not_retried()
    {
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(
            WithRetryAfter(HttpStatusCode.ServiceUnavailable, new RetryConditionHeaderValue(TimeSpan.FromSeconds(120)))));
        var (services, _) = Build(handler);
        using var _ = services;
        var stopwatch = Stopwatch.StartNew();

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, Ct);

        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Assert.Contains("returned an error (503", result.Error!.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_429_with_a_short_Retry_After_is_retried()
    {
        var answers = new Queue<HttpResponseMessage>([
            TooManyRequests(new RetryConditionHeaderValue(TimeSpan.FromSeconds(1))),
            FakeHttpHandler.Response(HttpStatusCode.OK, Read(AddressJson))]);
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(answers.Dequeue()));
        var (services, _) = Build(handler);
        using var _ = services;

        var result = await services.GetRequiredService<DawaClient>().GetAddressAsync(AddressId, Ct);

        Assert.True(result.IsOk, result.Error?.Message);
        Assert.Equal(2, handler.Requests.Count);
    }

    private static HttpResponseMessage TooManyRequests(RetryConditionHeaderValue retryAfter) =>
        WithRetryAfter(HttpStatusCode.TooManyRequests, retryAfter);

    private static HttpResponseMessage WithRetryAfter(HttpStatusCode status, RetryConditionHeaderValue retryAfter)
    {
        var response = FakeHttpHandler.Response(status, "");
        response.Headers.RetryAfter = retryAfter;
        return response;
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
            () => services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(Ct));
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
        using var server = ServerJson();

        Assert.Equal(version, server.RootElement.GetProperty("version").GetString());
        Assert.Equal(version, Assert.Single(server.RootElement.GetProperty("packages").EnumerateArray()).GetProperty("version").GetString());
    }

    // The MCP Registry proves that the NuGet package is ours by this line in the packed README.
    [Fact]
    public void Readme_names_the_server_as_server_json_does()
    {
        using var server = ServerJson();

        var readme = File.ReadAllText(Path.Combine(RepositoryRoot(), "README.md"));

        var name = server.RootElement.GetProperty("name").GetString();
        Assert.Contains($"<!-- mcp-name: {name} -->", readme);
    }

    [Fact]
    public void The_server_json_description_fits_the_registry_limit()
    {
        using var server = ServerJson();

        Assert.InRange(server.RootElement.GetProperty("description").GetString()!.Length, 1, 100);
    }

    // Starts the built server: Program.cs decides which configuration sources exist. A client may start it in any folder,
    // such as a project with its own appsettings.json.
    [Fact]
    public async Task A_broken_appsettings_json_in_the_working_folder_is_ignored_and_environment_variables_are_read()
    {
        var folder = Directory.CreateTempSubdirectory("DanskAdresseMcp-");
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, "appsettings.json"), "{ broken", Ct);
        var start = new ProcessStartInfo(ServerExecutable())
        {
            WorkingDirectory = folder.FullName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["DkOpenData__DanskAdresseApi__ApiKey"] = "Bearer test-key";
        using var server = Process.Start(start)!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var errors = server.StandardError.ReadToEndAsync(limit.Token);
            await server.StandardInput.WriteLineAsync(
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
            await server.StandardInput.FlushAsync(limit.Token);

            var response = await server.StandardOutput.ReadLineAsync(limit.Token);
            server.StandardInput.Close();
            await server.WaitForExitAsync(limit.Token);

            Assert.True(response?.Contains("\"serverInfo\"", StringComparison.Ordinal), await errors);
            Assert.Contains("Removed the 'Bearer' prefix", await errors);
        }
        finally
        {
            if (!server.HasExited) server.Kill();
            await server.WaitForExitAsync(CancellationToken.None);
            folder.Delete(recursive: true);
        }
    }

    // The server's own output folder, for the same configuration and runtime as the tests: only it has the runtime files.
    private static string ServerExecutable()
    {
        var tests = Path.Combine(RepositoryRoot(), "tests", "DanskAdresseMcp.Tests");
        var output = Path.GetRelativePath(tests, AppContext.BaseDirectory);
        return Path.Combine(RepositoryRoot(), "src", "DanskAdresseMcp", output,
            OperatingSystem.IsWindows() ? "DanskAdresseMcp.exe" : "DanskAdresseMcp");
    }

    private static JsonDocument ServerJson() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "DanskAdresseMcp", ".mcp", "server.json")));

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "DanskAdresseMcp.slnx")))
                return dir.FullName;
        throw new InvalidOperationException("DanskAdresseMcp.slnx not found above " + AppContext.BaseDirectory);
    }
}

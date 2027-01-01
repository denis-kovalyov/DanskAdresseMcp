using System.Net.Http.Headers;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Dawa;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DanskAdresseMcp;

public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>Registers the settings, the DanskAdresseAPI client and the address service.</summary>
    public static IServiceCollection AddDanskAdresseMcp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DanskAdresseApiOptions>()
            .Bind(configuration.GetSection(DanskAdresseApiOptions.Section))
            .PostConfigure(o => o.NormalizeKey());
        services.AddHostedService<ApiKeyStartupWarnings>();

        services.AddOptions<ServerOptions>()
            .Bind(configuration.GetSection(ServerOptions.Section))
            .Validate(
                o => o.ToolTimeoutSeconds is >= ServerOptions.MinToolTimeoutSeconds and <= ServerOptions.MaxToolTimeoutSeconds,
                $"DanskAdresseMcp__ToolTimeoutSeconds must be between {ServerOptions.MinToolTimeoutSeconds} and {ServerOptions.MaxToolTimeoutSeconds}.")
            .ValidateOnStart();

        services.AddHttpClient<DawaClient>((sp, client) =>
            {
                client.BaseAddress = DawaClient.BaseAddress;
                var key = sp.GetRequiredService<IOptions<DanskAdresseApiOptions>>().Value.Key;
                if (key is not null)
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            })
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.MaxDelay = MaxRetryDelay;
                // A response asking to wait longer than MaxRetryDelay (Retry-After on a 429, 503, ...) isn't retried:
                // MaxDelay doesn't cap a Retry-After delay, and waiting it out would end in the 30 s total timeout.
                var isTransient = options.Retry.ShouldHandle;
                options.Retry.ShouldHandle = async args => !IsLongRetryAfter(args.Outcome.Result) && await isTransient(args);
            });
        services.AddTransient<AddressService>();

        return services;
    }

    private static bool IsLongRetryAfter(HttpResponseMessage? response)
    {
        if (response?.Headers.RetryAfter is not { } retryAfter)
            return false;
        var wait = retryAfter.Delta ?? retryAfter.Date - DateTimeOffset.UtcNow;
        return wait > MaxRetryDelay;
    }
}

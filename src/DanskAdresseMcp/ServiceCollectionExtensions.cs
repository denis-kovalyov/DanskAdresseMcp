using System.Net.Http.Headers;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Dawa;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DanskAdresseMcp;

public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>Registers the DanskAdresseAPI client and the address service. Needs <see cref="OptionsRegistration.AddServerOptions"/>.</summary>
    public static IServiceCollection AddDanskAdresse(this IServiceCollection services)
    {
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

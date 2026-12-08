using System.Net;
using System.Net.Http.Headers;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Dawa;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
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
                // Waiting out a long Retry-After (e.g. a used-up quota) would run into the 30 s total timeout and hide
                // the 429; MaxDelay doesn't cap a Retry-After delay, so such a 429 isn't retried at all.
                options.Retry.ShouldHandle = args => ValueTask.FromResult(
                    !IsLongRetryAfter(args.Outcome.Result) && HttpClientResiliencePredicates.IsTransient(args.Outcome));
            });
        services.AddTransient<AddressService>();

        return services;
    }

    private static bool IsLongRetryAfter(HttpResponseMessage? response)
    {
        if (response?.StatusCode != HttpStatusCode.TooManyRequests || response.Headers.RetryAfter is not { } retryAfter)
            return false;
        var wait = retryAfter.Delta ?? retryAfter.Date - DateTimeOffset.UtcNow;
        return wait > MaxRetryDelay;
    }
}

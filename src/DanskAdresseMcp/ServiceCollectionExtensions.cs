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
                // A long Retry-After (e.g. a 429 when the quota is used up) would otherwise wait past the 30 s total
                // timeout. MaxDelay only caps Polly's own backoff, so the Retry-After delay is capped separately.
                options.Retry.MaxDelay = MaxRetryDelay;
                var retryAfter = options.Retry.DelayGenerator;
                if (retryAfter is not null)
                    options.Retry.DelayGenerator = async args =>
                    {
                        var delay = await retryAfter(args);
                        return delay > MaxRetryDelay ? MaxRetryDelay : delay;
                    };
            });
        services.AddTransient<AddressService>();

        return services;
    }
}

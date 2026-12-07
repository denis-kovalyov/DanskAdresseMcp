using System.Net.Http.Headers;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Dawa;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DanskAdresseMcp;

public static class ServiceCollectionExtensions
{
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
            .AddStandardResilienceHandler();
        services.AddTransient<AddressService>();

        return services;
    }
}

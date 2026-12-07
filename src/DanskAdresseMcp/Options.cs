using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DanskAdresseMcp;

/// <summary>DanskAdresseAPI settings. Environment variable: DkOpenData__DanskAdresseApi__ApiKey.</summary>
public sealed class DanskAdresseApiOptions
{
    public const string Section = "DkOpenData:DanskAdresseApi";
    private const string BearerPrefix = "Bearer ";

    public string? ApiKey { get; set; }

    /// <summary>The key as it is sent in the Authorization header, or null if none is set.</summary>
    public string? Key => Normalize(ApiKey);

    /// <summary>Trims whitespace and a "Bearer " prefix copied together with the key.</summary>
    internal static string? Normalize(string? raw)
    {
        var key = raw?.Trim() ?? "";
        if (key.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
            key = key[BearerPrefix.Length..].Trim();
        return key.Length == 0 ? null : key;
    }
}

/// <summary>Server settings. Environment variable: DanskAdresseMcp__ToolTimeoutSeconds.</summary>
public sealed class ServerOptions
{
    public const string Section = "DanskAdresseMcp";
    public const int MinToolTimeoutSeconds = 1;
    public const int MaxToolTimeoutSeconds = 600;

    /// <summary>Time limit for one tool call, however many requests it needs. Keep it below the MCP client's limit.</summary>
    public int ToolTimeoutSeconds { get; set; } = 50;

    public TimeSpan ToolTimeout => TimeSpan.FromSeconds(ToolTimeoutSeconds);
}

public static class OptionsRegistration
{
    public static IServiceCollection AddServerOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DanskAdresseApiOptions>()
            .Bind(configuration.GetSection(DanskAdresseApiOptions.Section));

        services.AddOptions<ServerOptions>()
            .Bind(configuration.GetSection(ServerOptions.Section))
            .Validate(
                o => o.ToolTimeoutSeconds is >= ServerOptions.MinToolTimeoutSeconds and <= ServerOptions.MaxToolTimeoutSeconds,
                $"DanskAdresseMcp__ToolTimeoutSeconds must be between {ServerOptions.MinToolTimeoutSeconds} and {ServerOptions.MaxToolTimeoutSeconds}.")
            .ValidateOnStart();

        return services;
    }
}

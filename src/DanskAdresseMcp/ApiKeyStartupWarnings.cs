using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DanskAdresseMcp;

/// <summary>
/// Logs what was wrong with the API key when the server starts. It starts anyway: without a usable key every tool call
/// explains the rejection to the model.
/// </summary>
internal sealed class ApiKeyStartupWarnings(IOptions<DanskAdresseApiOptions> options, ILogger<ApiKeyStartupWarnings> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var warning in options.Value.KeyWarnings)
            logger.LogWarning("{Warning}", warning);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

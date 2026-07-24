using Casework.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Casework.Infrastructure.Integrations;

/// <summary>
/// Default, self-contained implementation used when no external protocol endpoint is
/// configured (local dev, CI, the demo). It simulates the registration by logging and
/// returning a synthetic id, so the outbox pipeline is fully exercisable without a real
/// third-party system.
/// </summary>
public sealed class LoggingProtocolRegistry(ILogger<LoggingProtocolRegistry> logger) : IExternalProtocolRegistry
{
    public Task<string> RegisterAsync(string protocolNumber, string subject, CancellationToken cancellationToken)
    {
        var externalId = $"EXT-{protocolNumber}";
        logger.LogInformation(
            "Simulated external protocol registration for {ProtocolNumber} -> {ExternalId}",
            protocolNumber, externalId);
        return Task.FromResult(externalId);
    }
}

using System.Net.Http.Json;
using Casework.Application.Abstractions;

namespace Casework.Infrastructure.Integrations;

/// <summary>
/// REST implementation of <see cref="IExternalProtocolRegistry"/>, wired as a typed
/// <see cref="HttpClient"/> through <c>IHttpClientFactory</c> and wrapped in the standard
/// resilience handler (timeout, retry with backoff, circuit breaker). Selected instead of
/// <see cref="LoggingProtocolRegistry"/> when a base URL is configured.
/// </summary>
public sealed class HttpProtocolRegistry(HttpClient httpClient) : IExternalProtocolRegistry
{
    public async Task<string> RegisterAsync(string protocolNumber, string subject, CancellationToken cancellationToken)
    {
        var response = await httpClient.PostAsJsonAsync(
            "api/protocol",
            new { protocolNumber, subject },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<RegistrationResponse>(cancellationToken);
        return payload?.ExternalId ?? throw new InvalidOperationException("External protocol registry returned no id.");
    }

    private sealed record RegistrationResponse(string ExternalId);
}

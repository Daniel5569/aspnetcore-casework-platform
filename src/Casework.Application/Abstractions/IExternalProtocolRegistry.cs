namespace Casework.Application.Abstractions;

/// <summary>
/// Port to an external "protocollo" system (the legacy record-of-record every Italian
/// ente keeps). Implementations may talk REST or SOAP; the application only knows this
/// contract. Called asynchronously from the outbox worker so a slow or down external
/// system never blocks a citizen's request.
/// </summary>
public interface IExternalProtocolRegistry
{
    /// <summary>Registers the case and returns the external protocol id.</summary>
    Task<string> RegisterAsync(string protocolNumber, string subject, CancellationToken cancellationToken);
}

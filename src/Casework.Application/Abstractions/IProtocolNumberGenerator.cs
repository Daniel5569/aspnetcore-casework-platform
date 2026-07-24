namespace Casework.Application.Abstractions;

/// <summary>Produces the human-facing protocol number stamped on a new case.</summary>
public interface IProtocolNumberGenerator
{
    string Generate(string tenantCode, DateTimeOffset now);
}

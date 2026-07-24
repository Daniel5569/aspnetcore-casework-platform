using Casework.Application.Abstractions;

namespace Casework.Infrastructure.Services;

/// <summary>
/// Builds a readable, tenant-scoped protocol number, e.g. <c>RM-2026-3F9A2B7C</c>.
/// The date part comes from the injected clock (never <c>DateTime.Now</c>); the suffix
/// keeps it unique without a database round-trip.
/// </summary>
public sealed class ProtocolNumberGenerator : IProtocolNumberGenerator
{
    public string Generate(string tenantCode, DateTimeOffset now)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return $"{tenantCode}-{now:yyyy}-{suffix}";
    }
}

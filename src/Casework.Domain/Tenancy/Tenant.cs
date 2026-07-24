using Casework.Domain.Common;

namespace Casework.Domain.Tenancy;

/// <summary>A public body (ente) served by the platform. The root of data isolation.</summary>
public sealed class Tenant : Entity
{
    public string Name { get; private set; } = string.Empty;

    /// <summary>Short stable code used in protocol numbers, e.g. "RM" for Roma.</summary>
    public string Code { get; private set; } = string.Empty;

    private Tenant() { } // EF

    public Tenant(string name, string code)
    {
        Name = name;
        Code = code.ToUpperInvariant();
    }

    /// <summary>Creates a tenant with a fixed id — used by the seeder so tokens (dev and
    /// Keycloak) can reference a stable, well-known tenant.</summary>
    public Tenant(Guid id, string name, string code) : this(name, code) => Id = id;
}

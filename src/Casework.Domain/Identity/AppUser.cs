using Casework.Domain.Common;

namespace Casework.Domain.Identity;

/// <summary>An operator of the platform, belonging to exactly one tenant.</summary>
public sealed class AppUser : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    /// <summary>Subject claim from the identity provider (Keycloak <c>sub</c>).</summary>
    public string SubjectId { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }

    private AppUser() { } // EF

    public AppUser(Guid tenantId, string subjectId, string displayName, string email, UserRole role)
    {
        TenantId = tenantId;
        SubjectId = subjectId;
        DisplayName = displayName;
        Email = email;
        Role = role;
    }
}

namespace Casework.Domain.Identity;

/// <summary>
/// Application roles, ordered by privilege. Mapped from Keycloak realm roles onto
/// .NET claims at authentication time.
/// </summary>
public enum UserRole
{
    Citizen = 0,
    Clerk = 1,
    Supervisor = 2,
    Admin = 3
}

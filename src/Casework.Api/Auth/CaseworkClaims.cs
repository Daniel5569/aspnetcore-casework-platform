namespace Casework.Api.Auth;

/// <summary>Well-known claim and policy names used across the API.</summary>
public static class CaseworkClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string TenantId = "tenant_id";
}

public static class Policies
{
    public const string RequireClerk = nameof(RequireClerk);
    public const string RequireSupervisor = nameof(RequireSupervisor);
    public const string CanApproveCase = nameof(CanApproveCase);
}

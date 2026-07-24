using Casework.Application.Abstractions;
using Casework.Domain.Identity;

namespace Casework.Infrastructure.Persistence;

/// <summary>
/// The principal used outside an HTTP request — background workers, seeding, design-time
/// tooling. Its <see cref="TenantId"/> is null, which disables the tenant query filter so
/// system code can see across tenants.
/// </summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;
    public string SubjectId => "system";
    public string DisplayName => "System";
    public Guid? TenantId => null;
    public UserRole? Role => UserRole.Admin;
    public string CorrelationId => "system";

    public bool IsInRole(UserRole role) => true;
}

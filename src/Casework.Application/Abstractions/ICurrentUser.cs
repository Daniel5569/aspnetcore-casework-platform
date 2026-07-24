using Casework.Domain.Identity;

namespace Casework.Application.Abstractions;

/// <summary>
/// The identity of whoever is driving the current operation — an authenticated operator
/// during a request, or the "system" principal inside a background worker. Consumed by
/// the audit interceptor and the multi-tenant query filter, so data isolation never
/// depends on a developer remembering to filter by tenant.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Stable subject id from the identity provider; "system" for background work.</summary>
    string SubjectId { get; }

    string DisplayName { get; }

    /// <summary>The tenant the caller belongs to; <c>null</c> disables the tenant filter (system/tests).</summary>
    Guid? TenantId { get; }

    UserRole? Role { get; }

    /// <summary>Correlation id of the current request, stamped onto audit rows and logs.</summary>
    string CorrelationId { get; }

    bool IsInRole(UserRole role);
}

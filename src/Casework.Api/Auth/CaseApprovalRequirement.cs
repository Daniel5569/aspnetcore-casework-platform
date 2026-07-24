using Casework.Domain.Cases;
using Casework.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace Casework.Api.Auth;

/// <summary>Resource-based rule for approving a case.</summary>
public sealed class CaseApprovalRequirement : IAuthorizationRequirement;

/// <summary>
/// Enforces separation of duties on approval: the approver must be a Supervisor (or Admin),
/// must belong to the case's tenant, and must NOT be the same operator who instructed the
/// case. Evaluated against the loaded <see cref="CaseFile"/> (resource-based authorization).
/// </summary>
public sealed class CaseApprovalHandler
    : AuthorizationHandler<CaseApprovalRequirement, CaseFile>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CaseApprovalRequirement requirement,
        CaseFile resource)
    {
        var tenantClaim = context.User.FindFirst(CaseworkClaims.TenantId)?.Value;
        var subject = context.User.FindFirst(CaseworkClaims.Subject)?.Value;

        var isSupervisor = context.User.FindAll(CaseworkClaims.Role)
            .Any(c => Enum.TryParse<UserRole>(c.Value, true, out var r) && r >= UserRole.Supervisor);

        var sameTenant = Guid.TryParse(tenantClaim, out var tid) && tid == resource.TenantId;
        var isDifferentOfficer = resource.InstructedBySubjectId is null || resource.InstructedBySubjectId != subject;

        if (isSupervisor && sameTenant && isDifferentOfficer)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

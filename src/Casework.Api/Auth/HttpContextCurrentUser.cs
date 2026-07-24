using System.Security.Claims;
using Casework.Application.Abstractions;
using Casework.Domain.Identity;

namespace Casework.Api.Auth;

/// <summary>
/// Reads the caller's identity from the validated JWT on the current request. This is the
/// bridge between the transport (claims) and the domain (<see cref="ICurrentUser"/>) that
/// the tenant filter and audit trail rely on.
/// </summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public string SubjectId => Principal?.FindFirstValue(CaseworkClaims.Subject)
        ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? "anonymous";

    public string DisplayName => Principal?.FindFirstValue(CaseworkClaims.Name) ?? SubjectId;

    public Guid? TenantId =>
        Guid.TryParse(Principal?.FindFirstValue(CaseworkClaims.TenantId), out var id) ? id : null;

    public UserRole? Role
    {
        get
        {
            var roles = Principal?.FindAll(CaseworkClaims.Role).Select(c => c.Value) ?? [];
            UserRole? highest = null;
            foreach (var role in roles)
            {
                if (Enum.TryParse<UserRole>(role, ignoreCase: true, out var parsed) &&
                    (highest is null || parsed > highest))
                {
                    highest = parsed;
                }
            }

            return highest;
        }
    }

    public string CorrelationId =>
        accessor.HttpContext?.Items[CorrelationIdMiddleware.HeaderName] as string ?? "n/a";

    public bool IsInRole(UserRole role) => Role is { } r && r >= role;
}

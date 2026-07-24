using Casework.Api.Auth;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casework.Api.Endpoints;

/// <summary>
/// Development-only helper to obtain a local JWT for trying the API in Swagger without a
/// running Keycloak. Mapped only when the environment is Development.
/// </summary>
public static class DevTokenEndpoints
{
    public static IEndpointRouteBuilder MapDevTokenEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/dev/token", IssueToken)
            .WithTags("Dev")
            .WithSummary("DEV ONLY: mint a local JWT. role = Clerk|Supervisor|Admin, tenantCode = RM|MI.")
            .AllowAnonymous();

        return app;
    }

    private static async Task<Results<Ok<TokenResponse>, NotFound<string>>> IssueToken(
        string? role, string? tenantCode, DevTokenIssuer issuer, CaseworkDbContext db, CancellationToken ct)
    {
        var chosenRole = string.IsNullOrWhiteSpace(role) ? "Clerk" : role;
        var code = string.IsNullOrWhiteSpace(tenantCode) ? "RM" : tenantCode.ToUpperInvariant();

        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Code == code, ct);
        if (tenant is null)
        {
            return TypedResults.NotFound($"No tenant with code '{code}'. Seed the database first.");
        }

        var subject = $"dev-{chosenRole.ToLowerInvariant()}";
        var token = issuer.CreateToken(subject, $"Dev {chosenRole}", chosenRole, tenant.Id);

        return TypedResults.Ok(new TokenResponse(token, subject, chosenRole, tenant.Code, "Bearer " + token));
    }

    private sealed record TokenResponse(string Token, string Subject, string Role, string TenantCode, string AuthorizationHeader);
}

using System.Text.Json;
using Casework.Domain.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Casework.Api.Auth;

public static class AuthSetup
{
    /// <summary>
    /// Configures JWT Bearer authentication and the authorization policies. If
    /// <c>Jwt:Authority</c> is set the API validates tokens against that OIDC provider
    /// (Keycloak); otherwise it falls back to a local HS256 signing key for dev and tests.
    /// Either way, issuer, audience, lifetime and signature are all validated — never
    /// <c>ValidateIssuer = false</c>.
    /// </summary>
    public static IServiceCollection AddCaseworkAuth(this IServiceCollection services, IConfiguration config)
    {
        var authority = config["Jwt:Authority"];
        var issuer = config["Jwt:Issuer"];
        var audience = config["Jwt:Audience"];
        var signingKey = config["Jwt:SigningKey"];

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAudience = audience,
                    NameClaimType = CaseworkClaims.Name,
                    RoleClaimType = CaseworkClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                if (!string.IsNullOrWhiteSpace(authority))
                {
                    // OIDC / Keycloak: signing keys are discovered from the authority metadata.
                    options.Authority = authority;
                    options.RequireHttpsMetadata = authority.StartsWith("https", StringComparison.OrdinalIgnoreCase);
                    options.TokenValidationParameters.ValidIssuer = authority;
                }
                else
                {
                    // Local dev / integration tests: symmetric HS256 key.
                    options.TokenValidationParameters.ValidIssuer = issuer;
                    options.TokenValidationParameters.IssuerSigningKey =
                        new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(signingKey ?? string.Empty));
                }

                // Map Keycloak realm roles (realm_access.roles) onto flat "role" claims.
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        MapRealmRoles(context);
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.RequireClerk, p => p.RequireAssertion(ctx => HasRoleAtLeast(ctx, UserRole.Clerk)))
            .AddPolicy(Policies.RequireSupervisor, p => p.RequireAssertion(ctx => HasRoleAtLeast(ctx, UserRole.Supervisor)))
            .AddPolicy(Policies.CanApproveCase, p => p.AddRequirements(new CaseApprovalRequirement()));

        services.AddSingleton<IAuthorizationHandler, CaseApprovalHandler>();
        return services;
    }

    private static bool HasRoleAtLeast(AuthorizationHandlerContext ctx, UserRole minimum) =>
        ctx.User.FindAll(CaseworkClaims.Role)
            .Any(c => Enum.TryParse<UserRole>(c.Value, true, out var r) && r >= minimum);

    private static void MapRealmRoles(Microsoft.AspNetCore.Authentication.JwtBearer.TokenValidatedContext context)
    {
        if (context.Principal?.Identity is not System.Security.Claims.ClaimsIdentity identity)
        {
            return;
        }

        var realmAccess = context.Principal.FindFirst("realm_access")?.Value;
        if (string.IsNullOrEmpty(realmAccess))
        {
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(realmAccess);
            if (doc.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    var value = role.GetString();
                    if (!string.IsNullOrEmpty(value))
                    {
                        identity.AddClaim(new System.Security.Claims.Claim(CaseworkClaims.Role, value));
                    }
                }
            }
        }
        catch (JsonException)
        {
            // A malformed realm_access claim simply yields no mapped roles.
        }
    }
}

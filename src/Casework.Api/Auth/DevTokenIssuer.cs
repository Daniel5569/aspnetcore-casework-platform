using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Casework.Api.Auth;

/// <summary>
/// Mints local HS256 tokens for development and integration tests only, so Swagger and the
/// test host can call secured endpoints without a running Keycloak. It is registered and
/// exposed exclusively in the Development environment — never in production, where Keycloak
/// is the sole issuer.
/// </summary>
public sealed class DevTokenIssuer(IConfiguration config, TimeProvider clock)
{
    public string CreateToken(string subject, string name, string role, Guid tenantId)
    {
        var signingKey = config["Jwt:SigningKey"]
            ?? throw new InvalidOperationException("Jwt:SigningKey is required to issue local tokens.");

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var now = clock.GetUtcNow().UtcDateTime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = config["Jwt:Issuer"],
            Audience = config["Jwt:Audience"],
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddHours(8),
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                [CaseworkClaims.Subject] = subject,
                [CaseworkClaims.Name] = name,
                [CaseworkClaims.Role] = role,
                [CaseworkClaims.TenantId] = tenantId.ToString()
            }
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}

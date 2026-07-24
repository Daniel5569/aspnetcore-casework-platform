using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;

namespace Casework.Api.OpenApi;

/// <summary>
/// Declares the JWT Bearer security scheme on the generated OpenAPI document so the Scalar
/// UI shows an "Authorize" affordance and documents that endpoints are protected.
/// </summary>
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Paste a JWT. In Development, GET /dev/token to mint one."
        };

        document.SecurityRequirements.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            }] = []
        });

        return Task.CompletedTask;
    }
}

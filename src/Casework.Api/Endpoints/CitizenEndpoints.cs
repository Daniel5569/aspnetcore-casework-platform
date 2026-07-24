using Casework.Api.Auth;
using Casework.Api.Filters;
using Casework.Application.Abstractions;
using Casework.Application.Cases;
using Casework.Application.Citizens;
using Casework.Application.Common;
using Casework.Domain.Citizens;
using Casework.Domain.ValueObjects;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casework.Api.Endpoints;

public static class CitizenEndpoints
{
    public static IEndpointRouteBuilder MapCitizenEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/citizens")
            .WithTags("Citizens")
            .RequireAuthorization(Policies.RequireClerk);

        group.MapPost("/", CreateCitizen)
            .AddEndpointFilter<ValidationFilter<CreateCitizenRequest>>()
            .RequireRateLimiting("write")
            .WithSummary("Register a citizen (fiscal code validated by the domain value object).");

        group.MapGet("/", ListCitizens)
            .WithSummary("Paginated citizen list with masked fiscal codes.");

        return app;
    }

    private static async Task<Created<CitizenSummaryDto>> CreateCitizen(
        CreateCitizenRequest request, CaseworkDbContext db, ICurrentUser user, CancellationToken ct)
    {
        var tenantId = user.TenantId ?? throw new UnauthorizedAccessException("Token carries no tenant.");
        var fiscalCode = CodiceFiscale.Create(request.FiscalCode);

        var citizen = new Citizen(tenantId, fiscalCode, request.FullName, request.Email, request.Phone);
        db.Citizens.Add(citizen);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created(
            $"/api/v1/citizens/{citizen.Id}",
            new CitizenSummaryDto(citizen.Id, citizen.FullName, citizen.Email, citizen.FiscalCode.Masked()));
    }

    private static async Task<Ok<PagedResult<CitizenSummaryDto>>> ListCitizens(
        int? page, int? pageSize, string? search, CaseworkDbContext db, HttpContext http, CancellationToken ct)
    {
        var p = page is > 0 ? page.Value : 1;
        var size = Math.Clamp(pageSize ?? 20, 1, 100);

        var query = db.Citizens.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c => c.FullName.Contains(search) || c.Email.Contains(search));
        }

        var total = await query.LongCountAsync(ct);

        // Materialise the value object, then mask in memory (Masked() is not SQL-translatable).
        var rows = await query
            .OrderBy(c => c.FullName)
            .Skip((p - 1) * size)
            .Take(size)
            .Select(c => new { c.Id, c.FullName, c.Email, c.FiscalCode })
            .ToListAsync(ct);

        var items = rows
            .Select(r => new CitizenSummaryDto(r.Id, r.FullName, r.Email, r.FiscalCode.Masked()))
            .ToList();

        http.Response.Headers["X-Total-Count"] = total.ToString();
        return TypedResults.Ok(new PagedResult<CitizenSummaryDto>(items, p, size, total));
    }
}

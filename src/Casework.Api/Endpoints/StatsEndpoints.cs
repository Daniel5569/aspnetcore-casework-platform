using Casework.Api.Auth;
using Casework.Application.Cases;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casework.Api.Endpoints;

public static class StatsEndpoints
{
    public static IEndpointRouteBuilder MapStatsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/stats")
            .WithTags("Stats")
            .RequireAuthorization(Policies.RequireClerk);

        group.MapGet("/by-status", ByStatus)
            .WithSummary("Case counts grouped by status (LINQ GroupBy → SQL aggregate).");

        return app;
    }

    private static async Task<Ok<List<StatusCountDto>>> ByStatus(CaseworkDbContext db, CancellationToken ct)
    {
        var stats = await db.CaseFiles.AsNoTracking()
            .GroupBy(c => c.Status)
            .Select(g => new StatusCountDto(g.Key, g.Count()))
            .OrderBy(s => s.Status)
            .ToListAsync(ct);

        return TypedResults.Ok(stats);
    }
}

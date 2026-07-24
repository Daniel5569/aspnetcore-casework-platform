using Casework.Domain.Cases;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Casework.Admin.Pages;

public sealed class IndexModel(CaseworkDbContext db, TimeProvider clock) : PageModel
{
    public int Total { get; private set; }
    public int Overdue { get; private set; }
    public IReadOnlyList<StatusCount> Counts { get; private set; } = [];
    public IReadOnlyList<CaseRow> Recent { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        Counts = await db.CaseFiles.AsNoTracking()
            .GroupBy(c => c.Status)
            .Select(g => new StatusCount(g.Key, g.Count()))
            .ToListAsync(ct);

        Total = Counts.Sum(c => c.Count);

        Overdue = await db.CaseFiles.AsNoTracking()
            .CountAsync(c => c.DueAt != null && c.DecidedAt == null && now > c.DueAt && c.Status != CaseStatus.Archived, ct);

        Recent = await (
            from c in db.CaseFiles.AsNoTracking()
            join type in db.CaseTypes.AsNoTracking() on c.CaseTypeId equals type.Id
            join citizen in db.Citizens.AsNoTracking() on c.CitizenId equals citizen.Id
            orderby c.CreatedAt descending
            select new CaseRow(c.Id, c.ProtocolNumber, c.Subject, c.Status, type.Name, citizen.FullName, c.CreatedAt))
            .Take(8)
            .ToListAsync(ct);
    }

    public int CountFor(CaseStatus status) => Counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;

    public sealed record StatusCount(CaseStatus Status, int Count);
    public sealed record CaseRow(Guid Id, string Protocol, string Subject, CaseStatus Status, string Type, string Citizen, DateTimeOffset CreatedAt);
}

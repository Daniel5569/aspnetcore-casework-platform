using Casework.Domain.Cases;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casework.Admin.Controllers;

/// <summary>
/// A classic MVC controller (alongside the Razor Pages back-office) rendering an aggregate
/// report — demonstrating both UI models in one app, as the brief requires.
/// </summary>
[Route("reports")]
public sealed class ReportsController(CaseworkDbContext db, TimeProvider clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        // Aggregate in SQL, order in memory: EF cannot translate an ORDER BY that references a
        // column of the projected DTO, and the grouped result is only a handful of rows.
        var rows = await (
            from c in db.CaseFiles.AsNoTracking()
            join type in db.CaseTypes.AsNoTracking() on c.CaseTypeId equals type.Id
            group c by type.Name into g
            select new ReportsViewModel.TypeRow(
                g.Key,
                g.Count(),
                g.Count(x => x.Status == CaseStatus.Approved),
                g.Count(x => x.Status == CaseStatus.Rejected)))
            .ToListAsync(ct);

        var byType = rows.OrderByDescending(r => r.Total).ToList();

        var overdue = await db.CaseFiles.AsNoTracking()
            .CountAsync(c => c.DueAt != null && c.DecidedAt == null && now > c.DueAt && c.Status != CaseStatus.Archived, ct);

        return View(new ReportsViewModel(byType, overdue));
    }
}

public sealed record ReportsViewModel(IReadOnlyList<ReportsViewModel.TypeRow> ByType, int Overdue)
{
    public sealed record TypeRow(string Type, int Total, int Approved, int Rejected);
}

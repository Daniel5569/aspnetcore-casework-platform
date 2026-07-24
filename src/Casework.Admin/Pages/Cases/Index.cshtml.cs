using Casework.Domain.Cases;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Casework.Admin.Pages.Cases;

public sealed class IndexModel(CaseworkDbContext db, TimeProvider clock) : PageModel
{
    private const int PageSize = 15;

    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [BindProperty(SupportsGet = true, Name = "page")] public int PageNumber { get; set; } = 1;

    public IReadOnlyList<Row> Rows { get; private set; } = [];
    public long Total { get; private set; }
    public int CurrentPage => PageNumber < 1 ? 1 : PageNumber;
    public int TotalPages => (int)Math.Ceiling(Total / (double)PageSize);
    public CaseStatus? StatusFilter { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        if (Enum.TryParse<CaseStatus>(Status, out var parsed))
        {
            StatusFilter = parsed;
        }

        var query =
            from c in db.CaseFiles.AsNoTracking()
            join type in db.CaseTypes.AsNoTracking() on c.CaseTypeId equals type.Id
            join citizen in db.Citizens.AsNoTracking() on c.CitizenId equals citizen.Id
            select new { Case = c, TypeName = type.Name, CitizenName = citizen.FullName };

        if (StatusFilter is { } status)
        {
            query = query.Where(r => r.Case.Status == status);
        }

        Total = await query.LongCountAsync(ct);

        Rows = await query
            .OrderByDescending(r => r.Case.CreatedAt)
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(r => new Row(
                r.Case.Id, r.Case.ProtocolNumber, r.Case.Subject, r.Case.Status,
                r.TypeName, r.CitizenName, r.Case.DueAt,
                r.Case.DueAt != null && r.Case.DecidedAt == null && now > r.Case.DueAt && r.Case.Status != CaseStatus.Archived))
            .ToListAsync(ct);
    }

    public sealed record Row(
        Guid Id, string Protocol, string Subject, CaseStatus Status,
        string Type, string Citizen, DateTimeOffset? DueAt, bool IsOverdue);
}

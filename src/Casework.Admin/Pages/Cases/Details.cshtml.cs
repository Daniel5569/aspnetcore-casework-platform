using Casework.Domain.Cases;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Casework.Admin.Pages.Cases;

public sealed class DetailsModel(CaseworkDbContext db, TimeProvider clock) : PageModel
{
    public CaseView? Case { get; private set; }
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        Case = await LoadAsync(id, ct);
        return Case is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostApplyAsync(Guid id, CaseAction action, string? note, CancellationToken ct)
    {
        var caseFile = await db.CaseFiles.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (caseFile is null)
        {
            return NotFound();
        }

        try
        {
            caseFile.Apply(action, "back-office", clock.GetUtcNow(), string.IsNullOrWhiteSpace(note) ? null : note);
            await db.SaveChangesAsync(ct);
            return RedirectToPage(new { id });
        }
        catch (Casework.Domain.Common.IllegalCaseTransitionException ex)
        {
            Error = ex.Message;
            Case = await LoadAsync(id, ct);
            return Page();
        }
    }

    private async Task<CaseView?> LoadAsync(Guid id, CancellationToken ct)
    {
        var c = await db.CaseFiles.AsNoTracking()
            .Include(x => x.Documents)
            .Include(x => x.Transitions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (c is null)
        {
            return null;
        }

        var type = await db.CaseTypes.AsNoTracking().FirstAsync(t => t.Id == c.CaseTypeId, ct);
        var citizen = await db.Citizens.AsNoTracking().FirstAsync(z => z.Id == c.CitizenId, ct);

        return new CaseView
        {
            Id = c.Id,
            Protocol = c.ProtocolNumber,
            Subject = c.Subject,
            Status = c.Status,
            TypeName = type.Name,
            CitizenName = citizen.FullName,
            FiscalCode = citizen.FiscalCode.Masked(),
            SlaDays = c.SlaDays,
            SubmittedAt = c.SubmittedAt,
            DueAt = c.DueAt,
            DecidedAt = c.DecidedAt,
            IsOverdue = c.IsOverdue(clock.GetUtcNow()),
            AllowedActions = CaseWorkflow.AllowedActions(c.Status),
            Documents = [.. c.Documents.Select(d => new DocView(d.FileName, d.ContentType, d.SizeBytes, d.Sha256))],
            History = [.. c.Transitions.OrderBy(t => t.PerformedAt)
                .Select(t => new HistoryView(t.FromStatus, t.ToStatus, t.Action, t.PerformedBySubjectId, t.PerformedAt, t.Note))]
        };
    }

    public sealed class CaseView
    {
        public required Guid Id { get; init; }
        public required string Protocol { get; init; }
        public required string Subject { get; init; }
        public required CaseStatus Status { get; init; }
        public required string TypeName { get; init; }
        public required string CitizenName { get; init; }
        public required string FiscalCode { get; init; }
        public required int SlaDays { get; init; }
        public DateTimeOffset? SubmittedAt { get; init; }
        public DateTimeOffset? DueAt { get; init; }
        public DateTimeOffset? DecidedAt { get; init; }
        public required bool IsOverdue { get; init; }
        public required IReadOnlyList<CaseAction> AllowedActions { get; init; }
        public required IReadOnlyList<DocView> Documents { get; init; }
        public required IReadOnlyList<HistoryView> History { get; init; }
    }

    public sealed record DocView(string FileName, string ContentType, long SizeBytes, string Sha256);
    public sealed record HistoryView(CaseStatus From, CaseStatus To, CaseAction Action, string By, DateTimeOffset At, string? Note);
}

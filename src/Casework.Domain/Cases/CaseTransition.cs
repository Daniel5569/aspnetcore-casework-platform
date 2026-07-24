using Casework.Domain.Common;

namespace Casework.Domain.Cases;

/// <summary>
/// One recorded step in a case's life. Append-only: rows are inserted, never updated
/// or deleted, giving a full, ordered history of who moved the case and when.
/// </summary>
public sealed class CaseTransition : Entity
{
    public Guid CaseFileId { get; private set; }
    public CaseStatus FromStatus { get; private set; }
    public CaseStatus ToStatus { get; private set; }
    public CaseAction Action { get; private set; }
    public string PerformedBySubjectId { get; private set; } = string.Empty;
    public DateTimeOffset PerformedAt { get; private set; }
    public string? Note { get; private set; }

    private CaseTransition() { } // EF

    internal CaseTransition(
        Guid caseFileId,
        CaseStatus from,
        CaseStatus to,
        CaseAction action,
        string performedBySubjectId,
        DateTimeOffset performedAt,
        string? note)
    {
        CaseFileId = caseFileId;
        FromStatus = from;
        ToStatus = to;
        Action = action;
        PerformedBySubjectId = performedBySubjectId;
        PerformedAt = performedAt;
        Note = note;
    }
}

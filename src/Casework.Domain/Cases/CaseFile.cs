using Casework.Domain.Common;
using Casework.Domain.Documents;

namespace Casework.Domain.Cases;

/// <summary>
/// The aggregate root of the platform: a citizen's case (pratica). It owns its
/// documents and its transition history, and it is the <b>only</b> place a status
/// change can happen — always through <see cref="Apply"/>, always via the state machine.
/// </summary>
public sealed class CaseFile : Entity, ITenantOwned, ISoftDeletable, IAuditable
{
    private readonly List<CaseTransition> _transitions = [];
    private readonly List<Document> _documents = [];

    public Guid TenantId { get; private set; }
    public string ProtocolNumber { get; private set; } = string.Empty;
    public Guid CaseTypeId { get; private set; }
    public Guid CitizenId { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public CaseStatus Status { get; private set; } = CaseStatus.Draft;

    /// <summary>SLA length in days, snapshotted from the case type at creation.</summary>
    public int SlaDays { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>Deadline computed at submission — SLA breach reporting keys off this.</summary>
    public DateTimeOffset? DueAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>The operator currently handling the case.</summary>
    public string? AssignedToSubjectId { get; private set; }

    /// <summary>Who took the case into review — used to enforce separation of duties.</summary>
    public string? InstructedBySubjectId { get; private set; }

    /// <summary>Optimistic-concurrency token: SQL Server <c>rowversion</c>.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public bool IsDeleted { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = string.Empty;
    public DateTimeOffset? UpdatedAt { get; private set; }
    public string? UpdatedBy { get; private set; }

    public IReadOnlyCollection<CaseTransition> Transitions => _transitions.AsReadOnly();
    public IReadOnlyCollection<Document> Documents => _documents.AsReadOnly();

    private CaseFile() { } // EF

    public static CaseFile Draft(
        Guid tenantId,
        string protocolNumber,
        CaseType caseType,
        Guid citizenId,
        string subject)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return new CaseFile
        {
            TenantId = tenantId,
            ProtocolNumber = protocolNumber,
            CaseTypeId = caseType.Id,
            SlaDays = caseType.SlaDays,
            CitizenId = citizenId,
            Subject = subject,
            Status = CaseStatus.Draft
        };
    }

    /// <summary>
    /// Applies a workflow action. The new status comes from <see cref="CaseWorkflow"/>,
    /// which throws for any illegal move, so an invalid transition can never be persisted.
    /// A history row is appended for every successful step.
    /// </summary>
    public CaseTransition Apply(CaseAction action, string bySubjectId, DateTimeOffset now, string? note = null)
    {
        var from = Status;
        var to = CaseWorkflow.Next(from, action); // throws IllegalCaseTransitionException if illegal
        Status = to;

        switch (action)
        {
            case CaseAction.Submit:
                SubmittedAt = now;
                DueAt = now.AddDays(SlaDays);
                break;
            case CaseAction.BeginReview:
                AssignedToSubjectId = bySubjectId;
                InstructedBySubjectId ??= bySubjectId;
                break;
            case CaseAction.Approve:
            case CaseAction.Reject:
                DecidedAt = now;
                break;
        }

        var transition = new CaseTransition(Id, from, to, action, bySubjectId, now, note);
        _transitions.Add(transition);
        return transition;
    }

    public Document AttachDocument(Document document)
    {
        _documents.Add(document);
        return document;
    }

    /// <summary>True once the SLA deadline has passed on a case that is not yet decided.</summary>
    public bool IsOverdue(DateTimeOffset now) =>
        DueAt is { } due && DecidedAt is null && now > due && !CaseWorkflow.IsTerminal(Status);
}

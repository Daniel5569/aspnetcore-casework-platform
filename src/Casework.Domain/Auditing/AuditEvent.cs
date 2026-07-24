using Casework.Domain.Common;

namespace Casework.Domain.Auditing;

/// <summary>
/// An immutable record of a single write to the database, produced automatically by an
/// EF Core interceptor. Because it is generated in the persistence pipeline, no caller
/// can forget to write it.
/// </summary>
public sealed class AuditEvent : Entity
{
    public Guid? TenantId { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;

    /// <summary>Added / Modified / Deleted.</summary>
    public string Operation { get; private set; } = string.Empty;

    /// <summary>JSON snapshot of the changed columns (old → new). No personal data in clear.</summary>
    public string Changes { get; private set; } = string.Empty;

    public string PerformedBySubjectId { get; private set; } = string.Empty;
    public string CorrelationId { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }

    private AuditEvent() { } // EF

    public AuditEvent(
        Guid? tenantId,
        string entityType,
        string entityId,
        string operation,
        string changes,
        string performedBySubjectId,
        string correlationId,
        DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        EntityType = entityType;
        EntityId = entityId;
        Operation = operation;
        Changes = changes;
        PerformedBySubjectId = performedBySubjectId;
        CorrelationId = correlationId;
        OccurredAt = occurredAt;
    }
}

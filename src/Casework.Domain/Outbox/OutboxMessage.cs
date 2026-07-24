using Casework.Domain.Common;

namespace Casework.Domain.Outbox;

/// <summary>
/// A side effect (notification, integration call) queued inside the same transaction as
/// the business change that caused it. A background worker delivers it later with retries,
/// so the API request never blocks on a slow downstream and nothing is lost on a crash.
/// </summary>
public sealed class OutboxMessage : Entity
{
    public Guid? TenantId { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? Error { get; private set; }

    private OutboxMessage() { } // EF

    public OutboxMessage(Guid? tenantId, string type, string payload, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        Type = type;
        Payload = payload;
        OccurredAt = occurredAt;
    }

    public void MarkProcessed(DateTimeOffset when)
    {
        ProcessedAt = when;
        Error = null;
    }

    public void MarkFailed(string error) => Error = error;

    public void RecordAttempt() => Attempts++;
}

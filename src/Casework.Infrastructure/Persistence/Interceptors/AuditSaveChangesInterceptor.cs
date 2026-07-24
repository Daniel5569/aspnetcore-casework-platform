using System.Text.Json;
using Casework.Application.Abstractions;
using Casework.Domain.Auditing;
using Casework.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Casework.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Runs inside every <c>SaveChanges</c>. It (1) stamps the created/updated audit fields on
/// any <see cref="IAuditable"/> entity, and (2) writes an immutable <see cref="AuditEvent"/>
/// for each insert/update/delete. Because it lives in the persistence pipeline, auditing
/// cannot be bypassed or forgotten by a caller. Sensitive columns are redacted before
/// anything is written.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser, TimeProvider clock)
    : SaveChangesInterceptor
{
    private static readonly HashSet<string> RedactedColumns =
        new(StringComparer.OrdinalIgnoreCase) { "FiscalCode", "Email", "Phone", "RowVersion", "Password" };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            Handle(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            Handle(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Handle(DbContext context)
    {
        var now = clock.GetUtcNow();
        var subject = string.IsNullOrEmpty(currentUser.SubjectId) ? "system" : currentUser.SubjectId;
        var correlationId = string.IsNullOrEmpty(currentUser.CorrelationId) ? "n/a" : currentUser.CorrelationId;

        // Snapshot the tracked entries first: we are about to add AuditEvents and must not audit those.
        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => e.Entity is not AuditEvent and not Domain.Outbox.OutboxMessage)
            .ToList();

        var audits = new List<AuditEvent>();

        foreach (var entry in entries)
        {
            if (entry.Entity is IAuditable)
            {
                StampAuditFields(entry, now, subject);
            }

            var changes = BuildChanges(entry);
            var tenantId = entry.Entity is ITenantOwned owned ? owned.TenantId : currentUser.TenantId;

            audits.Add(new AuditEvent(
                tenantId,
                entry.Entity.GetType().Name,
                entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString() ?? string.Empty,
                entry.State.ToString(),
                JsonSerializer.Serialize(changes),
                subject,
                correlationId,
                now));
        }

        if (audits.Count > 0)
        {
            context.Set<AuditEvent>().AddRange(audits);
        }
    }

    private static void StampAuditFields(EntityEntry entry, DateTimeOffset now, string subject)
    {
        if (entry.State == EntityState.Added)
        {
            entry.Property(nameof(IAuditable.CreatedAt)).CurrentValue = now;
            entry.Property(nameof(IAuditable.CreatedBy)).CurrentValue = subject;
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(nameof(IAuditable.UpdatedAt)).CurrentValue = now;
            entry.Property(nameof(IAuditable.UpdatedBy)).CurrentValue = subject;
        }
    }

    private static Dictionary<string, object?> BuildChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            var name = prop.Metadata.Name;
            if (RedactedColumns.Contains(name))
            {
                changes[name] = "***";
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    changes[name] = prop.CurrentValue;
                    break;
                case EntityState.Deleted:
                    changes[name] = prop.OriginalValue;
                    break;
                case EntityState.Modified when prop.IsModified:
                    changes[name] = new { from = prop.OriginalValue, to = prop.CurrentValue };
                    break;
            }
        }

        return changes;
    }
}

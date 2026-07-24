using Casework.Application.Abstractions;
using Casework.Domain.Auditing;
using Casework.Domain.Cases;
using Casework.Domain.Citizens;
using Casework.Domain.Documents;
using Casework.Domain.Identity;
using Casework.Domain.Outbox;
using Casework.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Casework.Infrastructure.Persistence;

/// <summary>
/// The single unit of work for the platform (no generic repository on top — the
/// <see cref="DbContext"/> already is one). Multi-tenancy and soft-delete are enforced
/// here as global query filters keyed off <see cref="ICurrentUser"/>, so isolation does
/// not depend on any query remembering to filter.
/// </summary>
public sealed class CaseworkDbContext(DbContextOptions<CaseworkDbContext> options, ICurrentUser currentUser)
    : DbContext(options)
{
    private readonly ICurrentUser _currentUser = currentUser;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Citizen> Citizens => Set<Citizen>();
    public DbSet<CaseType> CaseTypes => Set<CaseType>();
    public DbSet<CaseFile> CaseFiles => Set<CaseFile>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<CaseTransition> CaseTransitions => Set<CaseTransition>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CaseworkDbContext).Assembly);

        // Global query filters. A null tenant (system principal / tests) sees everything;
        // an operator sees only their own tenant, and soft-deleted rows are always hidden.
        modelBuilder.Entity<CaseFile>()
            .HasQueryFilter(c => !c.IsDeleted && (_currentUser.TenantId == null || c.TenantId == _currentUser.TenantId));
        modelBuilder.Entity<Citizen>()
            .HasQueryFilter(c => _currentUser.TenantId == null || c.TenantId == _currentUser.TenantId);
        modelBuilder.Entity<CaseType>()
            .HasQueryFilter(c => _currentUser.TenantId == null || c.TenantId == _currentUser.TenantId);
        modelBuilder.Entity<Document>()
            .HasQueryFilter(c => _currentUser.TenantId == null || c.TenantId == _currentUser.TenantId);
        modelBuilder.Entity<AppUser>()
            .HasQueryFilter(c => _currentUser.TenantId == null || c.TenantId == _currentUser.TenantId);

        base.OnModelCreating(modelBuilder);
    }
}

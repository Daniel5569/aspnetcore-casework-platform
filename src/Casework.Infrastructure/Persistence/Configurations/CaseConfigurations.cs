using Casework.Domain.Cases;
using Casework.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casework.Infrastructure.Persistence.Configurations;

public sealed class CaseFileConfiguration : IEntityTypeConfiguration<CaseFile>
{
    public void Configure(EntityTypeBuilder<CaseFile> builder)
    {
        // SQL Server temporal table: every version of a case is retained automatically,
        // enabling "as of" history queries (GET /cases/{id}/history?asOf=...).
        builder.ToTable("CaseFiles", tb => tb.IsTemporal(t =>
        {
            t.HasPeriodStart("ValidFrom");
            t.HasPeriodEnd("ValidTo");
            t.UseHistoryTable("CaseFilesHistory");
        }));

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ProtocolNumber).HasMaxLength(40).IsRequired();
        builder.Property(c => c.Subject).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.AssignedToSubjectId).HasMaxLength(64);
        builder.Property(c => c.InstructedBySubjectId).HasMaxLength(64);
        builder.Property(c => c.CreatedBy).HasMaxLength(64).IsRequired();
        builder.Property(c => c.UpdatedBy).HasMaxLength(64);

        // Optimistic concurrency: two operators editing the same case → 409 Conflict.
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasIndex(c => new { c.TenantId, c.ProtocolNumber }).IsUnique();

        // Covering index for the default search: filter by tenant+status, order by CreatedAt.
        builder.HasIndex(c => new { c.TenantId, c.Status, c.CreatedAt })
            .HasDatabaseName("IX_CaseFiles_Tenant_Status_CreatedAt");

        // Supports the "overdue cases" report.
        builder.HasIndex(c => new { c.TenantId, c.DueAt })
            .HasDatabaseName("IX_CaseFiles_Tenant_DueAt");

        builder.HasMany(c => c.Transitions)
            .WithOne()
            .HasForeignKey(t => t.CaseFileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.Documents)
            .WithOne()
            .HasForeignKey(d => d.CaseFileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(c => c.Transitions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Documents).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class CaseTypeConfiguration : IEntityTypeConfiguration<CaseType>
{
    public void Configure(EntityTypeBuilder<CaseType> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).HasMaxLength(20).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(120).IsRequired();
        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class CaseTransitionConfiguration : IEntityTypeConfiguration<CaseTransition>
{
    public void Configure(EntityTypeBuilder<CaseTransition> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.FromStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.ToStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.Action).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.PerformedBySubjectId).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Note).HasMaxLength(1000);
        builder.HasIndex(t => new { t.CaseFileId, t.PerformedAt });
    }
}

public sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.FileName).HasMaxLength(260).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(128).IsRequired();
        builder.Property(d => d.Sha256).HasMaxLength(64).IsRequired();
        builder.Property(d => d.StorageKey).HasMaxLength(260).IsRequired();
        builder.Property(d => d.UploadedBySubjectId).HasMaxLength(64).IsRequired();
        builder.HasIndex(d => d.CaseFileId);
    }
}

using Casework.Domain.Citizens;
using Casework.Domain.Identity;
using Casework.Domain.Tenancy;
using Casework.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casework.Infrastructure.Persistence.Configurations;

public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Code).HasMaxLength(10).IsRequired();
        builder.HasIndex(t => t.Code).IsUnique();
    }
}

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.SubjectId).HasMaxLength(64).IsRequired();
        builder.Property(u => u.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(u => u.SubjectId).IsUnique();
    }
}

public sealed class CitizenConfiguration : IEntityTypeConfiguration<Citizen>
{
    public void Configure(EntityTypeBuilder<Citizen> builder)
    {
        builder.HasKey(c => c.Id);

        // Value object persisted as a single validated string column.
        builder.Property(c => c.FiscalCode)
            .HasConversion(cf => cf.Value, s => CodiceFiscale.Create(s))
            .HasColumnName("FiscalCode")
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(c => c.FullName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(40);

        builder.HasIndex(c => new { c.TenantId, c.FiscalCode }).IsUnique();
    }
}

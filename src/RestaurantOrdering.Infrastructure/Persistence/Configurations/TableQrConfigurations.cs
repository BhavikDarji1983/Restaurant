using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Infrastructure.Persistence.Configurations;

internal sealed class RestaurantSettingsConfiguration : IEntityTypeConfiguration<RestaurantSettings>
{
    public void Configure(EntityTypeBuilder<RestaurantSettings> builder)
    {
        builder.ToTable("RestaurantSettings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        builder.Property(x => x.ServiceChargePercent).HasPrecision(5, 2);
        builder.Property(x => x.QrDisplayMode).HasConversion<int>().HasDefaultValue(QrDisplayMode.DigitalMenu);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.RestaurantId).IsUnique();
    }
}

internal sealed class DiningAreaConfiguration : IEntityTypeConfiguration<DiningArea>
{
    public void Configure(EntityTypeBuilder<DiningArea> builder)
    {
        builder.ToTable("DiningAreas");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantBranch>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.RestaurantBranchId, x.Name }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.RestaurantBranchId, x.SortOrder });
    }
}

internal sealed class RestaurantTableConfiguration : IEntityTypeConfiguration<RestaurantTable>
{
    public void Configure(EntityTypeBuilder<RestaurantTable> builder)
    {
        builder.ToTable("RestaurantTables");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TableNumber).IsRequired().HasMaxLength(40);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantBranch>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<DiningArea>()
            .WithMany()
            .HasForeignKey(x => x.DiningAreaId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => new { x.RestaurantBranchId, x.TableNumber }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.RestaurantBranchId, x.IsActive });
    }
}

internal sealed class QrCodeTokenConfiguration : IEntityTypeConfiguration<QrCodeToken>
{
    public void Configure(EntityTypeBuilder<QrCodeToken> builder)
    {
        builder.ToTable("QrCodeTokens");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.TokenHint).IsRequired().HasMaxLength(16);
        builder.Property(x => x.RevokedReason).HasMaxLength(200);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantBranch>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RestaurantTable>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantTableId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.RestaurantTableId, x.RevokedAtUtc });
    }
}

internal sealed class CustomerSessionConfiguration : IEntityTypeConfiguration<CustomerSession>
{
    public void Configure(EntityTypeBuilder<CustomerSession> builder)
    {
        builder.ToTable("CustomerSessions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SessionTokenHash).IsRequired().HasMaxLength(128);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantBranch>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantTable>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantTableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<QrCodeToken>()
            .WithMany()
            .HasForeignKey(x => x.QrCodeTokenId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.SessionTokenHash).IsUnique();
        builder.HasIndex(x => new { x.RestaurantBranchId, x.ClosedAtUtc, x.ExpiresAtUtc });
    }
}

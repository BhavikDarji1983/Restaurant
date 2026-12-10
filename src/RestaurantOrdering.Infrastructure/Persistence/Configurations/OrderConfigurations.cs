using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.OrderNumber).IsRequired().HasMaxLength(40);
        builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(128);
        builder.Property(x => x.RequestPayloadHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.PaymentStatus).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        builder.Property(x => x.ServiceChargePercent).HasPrecision(5, 2);
        builder.Property(x => x.TableNumberSnapshot).IsRequired().HasMaxLength(40);
        builder.Property(x => x.CustomerNotes).HasMaxLength(500);

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.StatusHistory)
            .WithOne()
            .HasForeignKey(h => h.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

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

        builder.HasOne<CustomerSession>()
            .WithMany()
            .HasForeignKey(x => x.CustomerSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.RestaurantBranchId, x.OrderNumber }).IsUnique();
        builder.HasIndex(x => new { x.CustomerSessionId, x.IdempotencyKey }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.RestaurantBranchId, x.Status, x.PlacedAtUtc });
        builder.HasIndex(x => new { x.CustomerSessionId, x.PlacedAtUtc });
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ItemNameSnapshot).IsRequired().HasMaxLength(160);
        builder.Property(x => x.VariantNameSnapshot).HasMaxLength(100);
        builder.Property(x => x.SpecialInstructions).HasMaxLength(250);

        builder.HasMany(x => x.Modifiers)
            .WithOne()
            .HasForeignKey(m => m.OrderItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<MenuItem>()
            .WithMany()
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrderId);
    }
}

internal sealed class OrderItemModifierConfiguration : IEntityTypeConfiguration<OrderItemModifier>
{
    public void Configure(EntityTypeBuilder<OrderItemModifier> builder)
    {
        builder.ToTable("OrderItemModifiers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ModifierNameSnapshot).IsRequired().HasMaxLength(120);
        builder.HasIndex(x => x.OrderItemId);
    }
}

internal sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ToStatus).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.ActorType).IsRequired().HasMaxLength(30);
        builder.Property(x => x.ActorDisplayName).HasMaxLength(200);
        builder.Property(x => x.Reason).HasMaxLength(500);

        builder.HasIndex(x => new { x.OrderId, x.ChangedAtUtc });
    }
}

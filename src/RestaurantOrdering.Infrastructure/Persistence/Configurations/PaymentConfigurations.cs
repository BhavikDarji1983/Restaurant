using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Method).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.Provider).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.Status).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(128);
        builder.Property(x => x.RequestPayloadHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.ProviderOrderId).HasMaxLength(128);
        builder.Property(x => x.ProviderPaymentId).HasMaxLength(128);
        builder.Property(x => x.FailureCode).HasMaxLength(100);
        builder.Property(x => x.FailureReason).HasMaxLength(500);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.RecordedByDisplayName).HasMaxLength(200);

        builder.HasMany(x => x.Transactions)
            .WithOne()
            .HasForeignKey(t => t.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Refunds)
            .WithOne()
            .HasForeignKey(r => r.PaymentId)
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

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.OrderId, x.IdempotencyKey }).IsUnique();
        builder.HasIndex(x => new { x.Provider, x.ProviderOrderId })
            .IsUnique()
            .HasFilter("\"ProviderOrderId\" IS NOT NULL");
        builder.HasIndex(x => new { x.Provider, x.ProviderPaymentId })
            .IsUnique()
            .HasFilter("\"ProviderPaymentId\" IS NOT NULL");
        builder.HasIndex(x => new { x.TenantId, x.RestaurantBranchId, x.Status, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.OrderId, x.CreatedAtUtc });
    }
}

internal sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Provider).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.Type).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.ProviderEventId).HasMaxLength(128);
        builder.Property(x => x.ProviderReferenceId).HasMaxLength(128);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Status).IsRequired().HasMaxLength(64);
        builder.Property(x => x.RawPayloadJson).HasColumnType("jsonb");

        builder.HasIndex(x => new { x.Provider, x.ProviderEventId })
            .IsUnique()
            .HasFilter("\"ProviderEventId\" IS NOT NULL");
        builder.HasIndex(x => new { x.PaymentId, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.OrderId, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.Provider, x.ProviderReferenceId });
    }
}

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Provider).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.ProviderRefundId).HasMaxLength(128);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(128);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Status).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        builder.Property(x => x.FailureReason).HasMaxLength(500);
        builder.Property(x => x.RequestedByDisplayName).HasMaxLength(200);

        builder.HasIndex(x => new { x.PaymentId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("\"IdempotencyKey\" IS NOT NULL");
        builder.HasIndex(x => new { x.Provider, x.ProviderRefundId })
            .IsUnique()
            .HasFilter("\"ProviderRefundId\" IS NOT NULL");
        builder.HasIndex(x => new { x.PaymentId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.OrderId, x.CreatedAtUtc });
    }
}

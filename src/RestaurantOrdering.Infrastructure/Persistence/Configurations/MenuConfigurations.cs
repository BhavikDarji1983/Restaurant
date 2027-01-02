using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Infrastructure.Persistence.Configurations;

internal sealed class MenuCategoryConfiguration : IEntityTypeConfiguration<MenuCategory>
{
    public void Configure(EntityTypeBuilder<MenuCategory> builder)
    {
        builder.ToTable("MenuCategories");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(500);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.RestaurantId, x.Name }).IsUnique();
        builder.HasIndex(x => new { x.RestaurantId, x.IsActive, x.SortOrder });
    }
}

internal sealed class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("MenuItems");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(160);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Sku).HasMaxLength(64);
        builder.Property(x => x.ImageUrl).HasMaxLength(500);
        builder.Property(x => x.AllergenInfo).HasMaxLength(500);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<MenuCategory>()
            .WithMany()
            .HasForeignKey(x => x.MenuCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.RestaurantId, x.MenuCategoryId, x.IsActive, x.SortOrder });
    }
}

internal sealed class MenuItemVariantConfiguration : IEntityTypeConfiguration<MenuItemVariant>
{
    public void Configure(EntityTypeBuilder<MenuItemVariant> builder)
    {
        builder.ToTable("MenuItemVariants");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<MenuItem>()
            .WithMany()
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.MenuItemId, x.IsActive, x.SortOrder });
    }
}

internal sealed class MenuItemModifierGroupConfiguration : IEntityTypeConfiguration<MenuItemModifierGroup>
{
    public void Configure(EntityTypeBuilder<MenuItemModifierGroup> builder)
    {
        builder.ToTable("MenuItemModifierGroups");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<MenuItem>()
            .WithMany()
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.MenuItemId, x.IsActive, x.SortOrder });
    }
}

internal sealed class MenuItemModifierConfiguration : IEntityTypeConfiguration<MenuItemModifier>
{
    public void Configure(EntityTypeBuilder<MenuItemModifier> builder)
    {
        builder.ToTable("MenuItemModifiers");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<MenuItemModifierGroup>()
            .WithMany()
            .HasForeignKey(x => x.ModifierGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ModifierGroupId, x.IsActive, x.SortOrder });
    }
}

internal sealed class MenuItemAvailabilityConfiguration : IEntityTypeConfiguration<MenuItemAvailability>
{
    public void Configure(EntityTypeBuilder<MenuItemAvailability> builder)
    {
        builder.ToTable("MenuItemAvailability");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UnavailableReason).HasMaxLength(200);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RestaurantBranch>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<MenuItem>()
            .WithMany()
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.RestaurantBranchId, x.MenuItemId }).IsUnique();
        builder.HasIndex(x => new { x.RestaurantBranchId, x.IsAvailable });
    }
}

internal sealed class MenuBrochureConfiguration : IEntityTypeConfiguration<MenuBrochure>
{
    public void Configure(EntityTypeBuilder<MenuBrochure> builder)
    {
        builder.ToTable("MenuBrochures");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).IsRequired().HasMaxLength(160);
        builder.Property(x => x.Subtitle).HasMaxLength(300);
        builder.Property(x => x.FooterText).HasMaxLength(500);
        builder.Property(x => x.ThemeKey).IsRequired().HasMaxLength(40);
        builder.Property(x => x.PrimaryColorHex).HasMaxLength(7);
        builder.Property(x => x.AccentColorHex).HasMaxLength(7);
        builder.Property(x => x.LayoutStyle).IsRequired().HasMaxLength(30);
        builder.Property(x => x.UploadedAssetUrl).HasMaxLength(500);
        builder.Property(x => x.UploadedAssetContentType).HasMaxLength(100);
        builder.Property(x => x.UploadedAssetFileName).HasMaxLength(255);
        builder.Property(x => x.DraftSectionsJson).HasColumnType("jsonb");
        builder.Property(x => x.PublishedSectionsJson).HasColumnType("jsonb");

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.RestaurantId).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.IsPublished });
    }
}

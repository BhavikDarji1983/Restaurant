using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuItem : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public Guid MenuCategoryId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? Sku { get; private set; }
    public decimal BasePrice { get; private set; }
    public string? ImageUrl { get; private set; }
    public bool IsVegetarian { get; private set; }
    public bool IsVegan { get; private set; }
    public bool IsGlutenFree { get; private set; }
    public bool IsSpicy { get; private set; }
    public string? AllergenInfo { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private MenuItem()
    {
    }

    public MenuItem(
        Guid tenantId,
        Guid restaurantId,
        Guid menuCategoryId,
        string name,
        decimal basePrice,
        string? description = null,
        string? sku = null,
        bool isVegetarian = false,
        bool isVegan = false,
        bool isGlutenFree = false,
        bool isSpicy = false,
        string? allergenInfo = null,
        int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty || menuCategoryId == Guid.Empty)
        {
            throw new DomainException("invalid_menu_item_scope", "TenantId, RestaurantId, and MenuCategoryId are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        Update(
            menuCategoryId,
            name,
            basePrice,
            description,
            sku,
            isVegetarian,
            isVegan,
            isGlutenFree,
            isSpicy,
            allergenInfo,
            sortOrder,
            true);
    }

    public void Update(
        Guid menuCategoryId,
        string name,
        decimal basePrice,
        string? description,
        string? sku,
        bool isVegetarian,
        bool isVegan,
        bool isGlutenFree,
        bool isSpicy,
        string? allergenInfo,
        int sortOrder,
        bool isActive)
    {
        if (menuCategoryId == Guid.Empty)
        {
            throw new DomainException("invalid_category", "MenuCategoryId is required.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_item_name", "Menu item name is required.");
        }

        if (basePrice < 0m)
        {
            throw new DomainException("invalid_price", "BasePrice cannot be negative.");
        }

        MenuCategoryId = menuCategoryId;
        Name = name.Trim();
        BasePrice = decimal.Round(basePrice, 2, MidpointRounding.AwayFromZero);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Sku = string.IsNullOrWhiteSpace(sku) ? null : sku.Trim().ToUpperInvariant();
        IsVegetarian = isVegetarian;
        IsVegan = isVegan;
        IsGlutenFree = isGlutenFree;
        IsSpicy = isSpicy;
        AllergenInfo = string.IsNullOrWhiteSpace(allergenInfo) ? null : allergenInfo.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public void SetImageUrl(string? imageUrl)
    {
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
    }

    public void Deactivate() => IsActive = false;
}

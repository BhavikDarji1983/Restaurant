using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Menu;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class MenuDomainAndValidatorsTests
{
    [Fact]
    public void MenuItem_ValidatesNonNegativePriceAndRoundsToTwoDecimals()
    {
        Assert.Throws<DomainException>(() =>
            new MenuItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Soup", -1m));

        var item = new MenuItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            " Tomato Soup ",
            5.555m,
            isVegetarian: true,
            allergenInfo: "Dairy");

        Assert.Equal("Tomato Soup", item.Name);
        Assert.Equal(5.56m, item.BasePrice);
        Assert.True(item.IsVegetarian);
        Assert.Equal("Dairy", item.AllergenInfo);
    }

    [Fact]
    public void MenuItemModifierGroup_EnforcesSelectionBounds()
    {
        Assert.Throws<DomainException>(() =>
            new MenuItemModifierGroup(Guid.NewGuid(), Guid.NewGuid(), "Toppings", true, 0, 2));

        Assert.Throws<DomainException>(() =>
            new MenuItemModifierGroup(Guid.NewGuid(), Guid.NewGuid(), "Toppings", false, 3, 2));

        var group = new MenuItemModifierGroup(Guid.NewGuid(), Guid.NewGuid(), "Toppings", true, 1, 3);
        Assert.True(group.IsRequired);
        Assert.Equal(1, group.MinSelections);
        Assert.Equal(3, group.MaxSelections);
    }

    [Fact]
    public void CreateModifierGroupValidator_RejectsInvalidBounds()
    {
        var validator = new CreateModifierGroupRequestValidator();

        Assert.False(validator.Validate(new CreateModifierGroupRequest("Size", true, 0, 1)).IsValid);
        Assert.False(validator.Validate(new CreateModifierGroupRequest("Extras", false, 3, 2)).IsValid);
        Assert.True(validator.Validate(new CreateModifierGroupRequest("Extras", false, 0, 3)).IsValid);
    }
}

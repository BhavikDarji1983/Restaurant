using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class Phase3ValidatorsTests
{
    [Fact]
    public void RegisterTenantRequestValidator_ValidatesSlugAndCurrency()
    {
        var validator = new RegisterTenantRequestValidator();

        var invalid = validator.Validate(new RegisterTenantRequest(
            "Spice Garden",
            "Invalid Slug!",
            "Spice Garden",
            "Main",
            "MAIN",
            "UTC",
            "US",
            "Owner Name",
            "owner@spice.local",
            "StrongPass123"));

        var valid = validator.Validate(new RegisterTenantRequest(
            "Spice Garden",
            "spice-garden",
            "Spice Garden",
            "Main",
            "MAIN",
            "UTC",
            "INR",
            "Owner Name",
            "owner@spice.local",
            "StrongPass123"));

        Assert.False(invalid.IsValid);
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void UpdateRestaurantSettingsValidator_RejectsOutOfRangeValues()
    {
        var validator = new UpdateRestaurantSettingsRequestValidator();

        var invalid = validator.Validate(new UpdateRestaurantSettingsRequest("INR", -1m, 0m, true, 10));
        var valid = validator.Validate(new UpdateRestaurantSettingsRequest("INR", 5m, 2m, true, 180));

        Assert.False(invalid.IsValid);
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void CreateTableValidator_ValidatesNumberAndCapacity()
    {
        var validator = new CreateTableRequestValidator();

        Assert.False(validator.Validate(new CreateTableRequest("", 0)).IsValid);
        Assert.True(validator.Validate(new CreateTableRequest("T-01", 4)).IsValid);
    }
}

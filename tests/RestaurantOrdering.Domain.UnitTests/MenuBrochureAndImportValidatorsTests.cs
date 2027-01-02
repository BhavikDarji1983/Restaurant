using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class MenuBrochureAndImportValidatorsTests
{
    [Fact]
    public void MenuBrochure_ValidatesThemeLayoutHexAndPublishRules()
    {
        var brochure = new MenuBrochure(Guid.NewGuid(), Guid.NewGuid(), "Dinner Specials");
        Assert.Equal("classic", brochure.ThemeKey);
        Assert.Equal("cards", brochure.LayoutStyle);
        Assert.False(brochure.IsPublished);

        Assert.Throws<DomainException>(() =>
            brochure.UpdateDraft("Dinner", null, null, "neon", null, null, "cards", true, true, true, true, true, false, "[]"));
        Assert.Throws<DomainException>(() =>
            brochure.UpdateDraft("Dinner", null, null, "bistro", "not-hex", null, "cards", true, true, true, true, true, false, "[]"));
        Assert.Throws<DomainException>(() =>
            brochure.UpdateDraft("Dinner", null, null, "bistro", "#1e3a8a", null, "mosaic", true, true, true, true, true, false, "[]"));

        brochure.UpdateDraft(
            "Evening Menu",
            "Freshly prepared",
            "Thank you!",
            "DARK",
            "#1e3a8a",
            "#b45309",
            "TWO-COLUMN",
            true,
            true,
            true,
            false,
            false,
            useUploadedAsset: true,
            draftSectionsJson: "[]");

        Assert.Equal("dark", brochure.ThemeKey);
        Assert.Equal("two-column", brochure.LayoutStyle);
        Assert.Equal("#1E3A8A", brochure.PrimaryColorHex);
        Assert.Equal("#B45309", brochure.AccentColorHex);

        // Cannot publish in uploaded-asset mode without uploading an asset first.
        Assert.Throws<DomainException>(() => brochure.Publish(DateTimeOffset.UtcNow));

        brochure.SetUploadedAsset("/uploads/brochures/test.pdf", "application/pdf", "menu.pdf");
        var publishedAt = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        brochure.Publish(publishedAt);

        Assert.True(brochure.IsPublished);
        Assert.Equal(publishedAt, brochure.PublishedAtUtc);

        brochure.ClearUploadedAsset();
        Assert.Null(brochure.UploadedAssetUrl);
        Assert.False(brochure.UseUploadedAsset);
    }

    [Fact]
    public void RestaurantSettings_SetQrDisplayMode_TogglesMode()
    {
        var settings = new RestaurantSettings(Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(QrDisplayMode.DigitalMenu, settings.QrDisplayMode);

        settings.SetQrDisplayMode(QrDisplayMode.Brochure);
        Assert.Equal(QrDisplayMode.Brochure, settings.QrDisplayMode);

        settings.SetQrDisplayMode(QrDisplayMode.DigitalMenu);
        Assert.Equal(QrDisplayMode.DigitalMenu, settings.QrDisplayMode);
    }

    [Fact]
    public void ConfirmMenuImportRequestValidator_ValidatesRowsAndStrategy()
    {
        var validator = new ConfirmMenuImportRequestValidator();

        Assert.False(validator.Validate(new ConfirmMenuImportRequest([])).IsValid);
        Assert.False(validator.Validate(new ConfirmMenuImportRequest(
            [new ConfirmMenuImportItemRequest("Mains", "Pasta", -5m)],
            "skip")).IsValid);
        Assert.False(validator.Validate(new ConfirmMenuImportRequest(
            [new ConfirmMenuImportItemRequest("Mains", "Pasta", 12m)],
            "overwrite")).IsValid);

        var valid = validator.Validate(new ConfirmMenuImportRequest(
            [new ConfirmMenuImportItemRequest("Mains", "Pasta", 12.50m, "Creamy Alfredo", IsVegetarian: true)],
            "update",
            AutoCreateCategories: true));
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void BrochureAndQrModeValidators_EnforceValidOptions()
    {
        var brochureValidator = new SaveMenuBrochureRequestValidator();
        Assert.False(brochureValidator.Validate(new SaveMenuBrochureRequest(
            "", null, null, "classic", null, null, "cards", true, true, true, true, true, false, [])).IsValid);
        Assert.False(brochureValidator.Validate(new SaveMenuBrochureRequest(
            "Valid", null, null, "invalid-theme", null, null, "cards", true, true, true, true, true, false, [])).IsValid);
        Assert.True(brochureValidator.Validate(new SaveMenuBrochureRequest(
            "Valid Menu", "Sub", "Foot", "bistro", "#B45309", "#1E40AF", "two-column", true, true, true, true, true, false,
            [new BrochureSectionDto("s1", "Starters", null, null, 1, [])])).IsValid);

        var modeValidator = new UpdateQrDisplayModeRequestValidator();
        Assert.False(modeValidator.Validate(new UpdateQrDisplayModeRequest("InvalidMode")).IsValid);
        Assert.True(modeValidator.Validate(new UpdateQrDisplayModeRequest("Brochure")).IsValid);
        Assert.True(modeValidator.Validate(new UpdateQrDisplayModeRequest("digitalmenu")).IsValid);
    }
}

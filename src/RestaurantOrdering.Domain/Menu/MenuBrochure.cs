using System.Text.RegularExpressions;
using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed partial class MenuBrochure : BaseEntity
{
    private static readonly string[] AllowedThemes = ["classic", "bistro", "minimal", "dark"];
    private static readonly string[] AllowedLayouts = ["single-column", "two-column", "cards"];

    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Subtitle { get; private set; }
    public string? FooterText { get; private set; }
    public string ThemeKey { get; private set; } = "classic";
    public string? PrimaryColorHex { get; private set; }
    public string? AccentColorHex { get; private set; }
    public string LayoutStyle { get; private set; } = "cards";
    public bool ShowLogo { get; private set; } = true;
    public bool ShowPrices { get; private set; } = true;
    public bool ShowDescriptions { get; private set; } = true;
    public bool ShowDietaryBadges { get; private set; } = true;
    public bool ShowItemImages { get; private set; } = true;
    public bool UseUploadedAsset { get; private set; }
    public string? UploadedAssetUrl { get; private set; }
    public string? UploadedAssetContentType { get; private set; }
    public string? UploadedAssetFileName { get; private set; }
    public string? DraftSectionsJson { get; private set; }
    public string? PublishedSectionsJson { get; private set; }
    public bool IsPublished { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }

    private MenuBrochure()
    {
    }

    public MenuBrochure(Guid tenantId, Guid restaurantId, string title)
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty)
        {
            throw new DomainException("invalid_brochure_scope", "TenantId and RestaurantId are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        UpdateDraft(
            title,
            subtitle: null,
            footerText: null,
            themeKey: "classic",
            primaryColorHex: null,
            accentColorHex: null,
            layoutStyle: "cards",
            showLogo: true,
            showPrices: true,
            showDescriptions: true,
            showDietaryBadges: true,
            showItemImages: true,
            useUploadedAsset: false,
            draftSectionsJson: "[]");
    }

    public void UpdateDraft(
        string title,
        string? subtitle,
        string? footerText,
        string themeKey,
        string? primaryColorHex,
        string? accentColorHex,
        string layoutStyle,
        bool showLogo,
        bool showPrices,
        bool showDescriptions,
        bool showDietaryBadges,
        bool showItemImages,
        bool useUploadedAsset,
        string draftSectionsJson)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("invalid_brochure_title", "Brochure title is required.");
        }

        var normalizedTheme = string.IsNullOrWhiteSpace(themeKey)
            ? "classic"
            : themeKey.Trim().ToLowerInvariant();
        if (!AllowedThemes.Contains(normalizedTheme, StringComparer.Ordinal))
        {
            throw new DomainException(
                "invalid_brochure_theme",
                $"Theme must be one of: {string.Join(", ", AllowedThemes)}.");
        }

        var normalizedLayout = string.IsNullOrWhiteSpace(layoutStyle)
            ? "cards"
            : layoutStyle.Trim().ToLowerInvariant();
        if (!AllowedLayouts.Contains(normalizedLayout, StringComparer.Ordinal))
        {
            throw new DomainException(
                "invalid_brochure_layout",
                $"Layout must be one of: {string.Join(", ", AllowedLayouts)}.");
        }

        Title = title.Trim();
        Subtitle = string.IsNullOrWhiteSpace(subtitle) ? null : subtitle.Trim();
        FooterText = string.IsNullOrWhiteSpace(footerText) ? null : footerText.Trim();
        ThemeKey = normalizedTheme;
        PrimaryColorHex = NormalizeHexColor(primaryColorHex, "invalid_primary_color");
        AccentColorHex = NormalizeHexColor(accentColorHex, "invalid_accent_color");
        LayoutStyle = normalizedLayout;
        ShowLogo = showLogo;
        ShowPrices = showPrices;
        ShowDescriptions = showDescriptions;
        ShowDietaryBadges = showDietaryBadges;
        ShowItemImages = showItemImages;
        UseUploadedAsset = useUploadedAsset;
        DraftSectionsJson = string.IsNullOrWhiteSpace(draftSectionsJson) ? "[]" : draftSectionsJson;
    }

    public void SetUploadedAsset(string url, string contentType, string fileName)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new DomainException("invalid_brochure_asset", "Uploaded brochure asset URL is required.");
        }

        UploadedAssetUrl = url.Trim();
        UploadedAssetContentType = string.IsNullOrWhiteSpace(contentType) ? null : contentType.Trim();
        UploadedAssetFileName = string.IsNullOrWhiteSpace(fileName) ? null : fileName.Trim();
        UseUploadedAsset = true;
    }

    public void ClearUploadedAsset()
    {
        UploadedAssetUrl = null;
        UploadedAssetContentType = null;
        UploadedAssetFileName = null;
        UseUploadedAsset = false;
    }

    public void Publish(DateTimeOffset utcNow)
    {
        if (UseUploadedAsset && string.IsNullOrWhiteSpace(UploadedAssetUrl))
        {
            throw new DomainException(
                "missing_brochure_asset",
                "Upload a brochure PDF or image before publishing in uploaded-asset mode.");
        }

        PublishedSectionsJson = DraftSectionsJson ?? "[]";
        IsPublished = true;
        PublishedAtUtc = utcNow;
    }

    private static string? NormalizeHexColor(string? value, string errorCode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (!HexColorRegex().IsMatch(trimmed))
        {
            throw new DomainException(errorCode, "Color must be a 6-digit hex value like #B45309.");
        }

        return trimmed.ToUpperInvariant();
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();
}

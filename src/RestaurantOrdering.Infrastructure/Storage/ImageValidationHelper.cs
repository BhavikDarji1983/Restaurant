using RestaurantOrdering.Application.Common.Exceptions;

namespace RestaurantOrdering.Infrastructure.Storage;

internal static class ImageValidationHelper
{
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    public static string ValidateAndGetExtension(
        string contentType,
        long contentLength,
        long maxFileSizeBytes)
    {
        if (contentLength <= 0 || contentLength > maxFileSizeBytes)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Image"] = [$"Image size must be between 1 byte and {maxFileSizeBytes / (1024 * 1024)} MB."]
            });
        }

        if (!AllowedContentTypes.TryGetValue(contentType, out var safeExtension))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Image"] = ["Only JPEG, PNG, and WebP images are supported."]
            });
        }

        return safeExtension;
    }

    public static string BuildMenuItemBlobKey(Guid tenantId, Guid menuItemId, string extension) =>
        $"menu-items/{tenantId:N}/{menuItemId:N}/{Guid.NewGuid():N}{extension}";

    public static string BuildTenantLogoBlobKey(Guid tenantId, string extension) =>
        $"tenant-logos/{tenantId:N}/{Guid.NewGuid():N}{extension}";
}

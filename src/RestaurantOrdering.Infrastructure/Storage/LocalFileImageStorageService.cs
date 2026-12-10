using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;

namespace RestaurantOrdering.Infrastructure.Storage;

public sealed class ImageStorageOptions
{
    public const string SectionName = "ImageStorage";
    public string RootDirectory { get; init; } = "uploads";
    public string PublicRequestPath { get; init; } = "/uploads";
    public long MaxFileSizeBytes { get; init; } = 5 * 1024 * 1024;
}

public sealed class LocalFileImageStorageService : IImageStorageService
{
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    private readonly ImageStorageOptions _options;

    public LocalFileImageStorageService(IOptions<ImageStorageOptions> options)
    {
        _options = options.Value;
    }

    public Task<StoredImageResult> SaveMenuItemImageAsync(
        Guid tenantId,
        Guid menuItemId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var relativeFolder = Path.Combine("menu-items", tenantId.ToString("N"), menuItemId.ToString("N"));
        return SaveValidatedImageAsync(relativeFolder, content, contentType, contentLength, cancellationToken);
    }

    public Task<StoredImageResult> SaveTenantLogoAsync(
        Guid tenantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var relativeFolder = Path.Combine("tenant-logos", tenantId.ToString("N"));
        return SaveValidatedImageAsync(relativeFolder, content, contentType, contentLength, cancellationToken);
    }

    private async Task<StoredImageResult> SaveValidatedImageAsync(
        string relativeFolder,
        Stream content,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        if (contentLength <= 0 || contentLength > _options.MaxFileSizeBytes)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Image"] = [$"Image size must be between 1 byte and {_options.MaxFileSizeBytes / (1024 * 1024)} MB."]
            });
        }

        if (!AllowedContentTypes.TryGetValue(contentType, out var safeExtension))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Image"] = ["Only JPEG, PNG, and WebP images are supported."]
            });
        }

        var rootFullPath = Path.GetFullPath(_options.RootDirectory);
        var targetFolder = Path.Combine(rootFullPath, relativeFolder);
        Directory.CreateDirectory(targetFolder);

        var safeFileName = $"{Guid.NewGuid():N}{safeExtension}";
        var fullFilePath = Path.Combine(targetFolder, safeFileName);

        await using (var fileStream = new FileStream(fullFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(fileStream, cancellationToken);
        }

        var storageKey = Path.Combine(relativeFolder, safeFileName).Replace('\\', '/');
        var prefix = _options.PublicRequestPath.TrimEnd('/');
        var publicUrl = $"{prefix}/{storageKey}";

        return new StoredImageResult(publicUrl, storageKey);
    }

    public Task DeleteImageAsync(string? imageUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return Task.CompletedTask;
        }

        var prefix = _options.PublicRequestPath.TrimEnd('/') + "/";
        if (!imageUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var relativePath = imageUrl[prefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var rootFullPath = Path.GetFullPath(_options.RootDirectory);
        var targetFullPath = Path.GetFullPath(Path.Combine(rootFullPath, relativePath));

        // Guard against path traversal outside the storage root.
        if (targetFullPath.StartsWith(rootFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(targetFullPath))
        {
            File.Delete(targetFullPath);
        }

        return Task.CompletedTask;
    }
}

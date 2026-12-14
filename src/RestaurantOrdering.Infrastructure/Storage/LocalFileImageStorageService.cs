using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Interfaces;

namespace RestaurantOrdering.Infrastructure.Storage;

public sealed class ImageStorageOptions
{
    public const string SectionName = "ImageStorage";
    public string Provider { get; init; } = "Local";
    public string RootDirectory { get; init; } = "uploads";
    public string PublicRequestPath { get; init; } = "/uploads";
    public long MaxFileSizeBytes { get; init; } = 5 * 1024 * 1024;
    public AzureBlobStorageOptions AzureBlob { get; init; } = new();
}

public sealed class AzureBlobStorageOptions
{
    public string? ConnectionString { get; init; }
    public string ContainerName { get; init; } = "restaurant-images";
    public string? PublicBaseUrl { get; init; }
    public bool CreateContainerIfNotExists { get; init; } = true;
}

public sealed class LocalFileImageStorageService : IImageStorageService
{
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
        var ext = ImageValidationHelper.ValidateAndGetExtension(contentType, contentLength, _options.MaxFileSizeBytes);
        var storageKey = ImageValidationHelper.BuildMenuItemBlobKey(tenantId, menuItemId, ext);
        return SaveToDiskAsync(storageKey, content, cancellationToken);
    }

    public Task<StoredImageResult> SaveTenantLogoAsync(
        Guid tenantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var ext = ImageValidationHelper.ValidateAndGetExtension(contentType, contentLength, _options.MaxFileSizeBytes);
        var storageKey = ImageValidationHelper.BuildTenantLogoBlobKey(tenantId, ext);
        return SaveToDiskAsync(storageKey, content, cancellationToken);
    }

    private async Task<StoredImageResult> SaveToDiskAsync(
        string storageKey,
        Stream content,
        CancellationToken cancellationToken)
    {
        var rootFullPath = Path.GetFullPath(_options.RootDirectory);
        var relativeOsPath = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var fullFilePath = Path.GetFullPath(Path.Combine(rootFullPath, relativeOsPath));

        if (!fullFilePath.StartsWith(rootFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Resolved image target path escapes storage root.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullFilePath)!);

        await using (var fileStream = new FileStream(fullFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(fileStream, cancellationToken);
        }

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

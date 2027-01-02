using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;

namespace RestaurantOrdering.Infrastructure.Storage;

internal static class BrochureAssetValidationHelper
{
    public const long MaxBrochureAssetBytes = 10 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = ".pdf",
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    public static (string Extension, string NormalizedContentType) Validate(string contentType, long contentLength)
    {
        if (contentLength <= 0 || contentLength > MaxBrochureAssetBytes)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = [$"Brochure asset size must be between 1 byte and {MaxBrochureAssetBytes / (1024 * 1024)} MB."]
            });
        }

        if (!AllowedContentTypes.TryGetValue(contentType, out var ext))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["Only PDF, JPEG, PNG, and WebP brochure assets are supported."]
            });
        }

        var normalized = string.Equals(contentType, "image/jpg", StringComparison.OrdinalIgnoreCase)
            ? "image/jpeg"
            : contentType.ToLowerInvariant();

        return (ext, normalized);
    }

    public static string BuildBlobKey(Guid tenantId, Guid restaurantId, string extension) =>
        $"brochures/{tenantId:N}/{restaurantId:N}/{Guid.NewGuid():N}{extension}";
}

public sealed class LocalFileBrochureAssetStorageService : IBrochureAssetStorageService
{
    private readonly ImageStorageOptions _options;

    public LocalFileBrochureAssetStorageService(IOptions<ImageStorageOptions> options)
    {
        _options = options.Value;
    }

    public async Task<StoredBrochureAssetResult> SaveBrochureAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var (ext, normalizedMime) = BrochureAssetValidationHelper.Validate(contentType, contentLength);
        var storageKey = BrochureAssetValidationHelper.BuildBlobKey(tenantId, restaurantId, ext);

        var rootFullPath = Path.GetFullPath(_options.RootDirectory);
        var fullFilePath = Path.GetFullPath(Path.Combine(rootFullPath, storageKey.Replace('/', Path.DirectorySeparatorChar)));

        if (!fullFilePath.StartsWith(rootFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Resolved brochure path escapes storage root.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullFilePath)!);

        await using (var fileStream = new FileStream(fullFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(fileStream, cancellationToken);
        }

        var publicUrl = $"{_options.PublicRequestPath.TrimEnd('/')}/{storageKey}";
        return new StoredBrochureAssetResult(publicUrl, storageKey, normalizedMime);
    }

    public Task DeleteAssetAsync(string? assetUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetUrl))
        {
            return Task.CompletedTask;
        }

        var prefix = _options.PublicRequestPath.TrimEnd('/') + "/";
        if (!assetUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var relativeKey = assetUrl[prefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var rootFullPath = Path.GetFullPath(_options.RootDirectory);
        var fullFilePath = Path.GetFullPath(Path.Combine(rootFullPath, relativeKey));

        if (fullFilePath.StartsWith(rootFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(fullFilePath))
        {
            File.Delete(fullFilePath);
        }

        return Task.CompletedTask;
    }
}

public sealed class AzureBlobBrochureAssetStorageService : IBrochureAssetStorageService
{
    private readonly ImageStorageOptions _options;
    private readonly BlobContainerClient _containerClient;
    private readonly ILogger<AzureBlobBrochureAssetStorageService> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile bool _initialized;

    public AzureBlobBrochureAssetStorageService(
        IOptions<ImageStorageOptions> options,
        ILogger<AzureBlobBrochureAssetStorageService> logger)
    {
        _options = options.Value;
        _logger = logger;

        var blobOptions = _options.AzureBlob;
        if (string.IsNullOrWhiteSpace(blobOptions.ConnectionString))
        {
            throw new InvalidOperationException(
                "ImageStorage:AzureBlob:ConnectionString must be configured when ImageStorage:Provider is 'AzureBlob'.");
        }

        var containerName = string.IsNullOrWhiteSpace(blobOptions.ContainerName)
            ? "restaurant-images"
            : blobOptions.ContainerName.Trim().ToLowerInvariant();

        _containerClient = new BlobServiceClient(blobOptions.ConnectionString).GetBlobContainerClient(containerName);
    }

    public async Task<StoredBrochureAssetResult> SaveBrochureAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var (ext, normalizedMime) = BrochureAssetValidationHelper.Validate(contentType, contentLength);
        var blobKey = BrochureAssetValidationHelper.BuildBlobKey(tenantId, restaurantId, ext);

        await EnsureContainerAsync(cancellationToken);

        var blobClient = _containerClient.GetBlobClient(blobKey);
        await blobClient.UploadAsync(
            content,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = normalizedMime }
            },
            cancellationToken);

        var publicUrl = string.IsNullOrWhiteSpace(_options.AzureBlob.PublicBaseUrl)
            ? blobClient.Uri.ToString()
            : $"{_options.AzureBlob.PublicBaseUrl.TrimEnd('/')}/{blobKey}";

        return new StoredBrochureAssetResult(publicUrl, blobKey, normalizedMime);
    }

    public async Task DeleteAssetAsync(string? assetUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetUrl))
        {
            return;
        }

        try
        {
            var uri = new Uri(assetUrl);
            var marker = "/brochures/";
            var idx = uri.AbsolutePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return;
            }

            var blobKey = uri.AbsolutePath[(idx + 1)..];
            await EnsureContainerAsync(cancellationToken);
            await _containerClient.GetBlobClient(blobKey)
                .DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed deleting brochure asset '{AssetUrl}'.", assetUrl);
        }
    }

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_initialized || !_options.AzureBlob.CreateContainerIfNotExists)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (!_initialized)
            {
                await _containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);
                _initialized = true;
            }
        }
        finally
        {
            _initLock.Release();
        }
    }
}

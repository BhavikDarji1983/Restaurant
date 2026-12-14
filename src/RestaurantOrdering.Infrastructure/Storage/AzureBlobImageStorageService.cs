using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Interfaces;

namespace RestaurantOrdering.Infrastructure.Storage;

public sealed class AzureBlobImageStorageService : IImageStorageService
{
    private readonly ImageStorageOptions _options;
    private readonly BlobContainerClient _containerClient;
    private readonly ILogger<AzureBlobImageStorageService> _logger;
    private readonly SemaphoreSlim _containerInitLock = new(1, 1);
    private volatile bool _containerInitialized;

    public AzureBlobImageStorageService(
        IOptions<ImageStorageOptions> options,
        ILogger<AzureBlobImageStorageService> logger)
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

        var serviceClient = new BlobServiceClient(blobOptions.ConnectionString);
        _containerClient = serviceClient.GetBlobContainerClient(containerName);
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
        var blobKey = ImageValidationHelper.BuildMenuItemBlobKey(tenantId, menuItemId, ext);
        return UploadBlobAsync(blobKey, content, contentType, cancellationToken);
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
        var blobKey = ImageValidationHelper.BuildTenantLogoBlobKey(tenantId, ext);
        return UploadBlobAsync(blobKey, content, contentType, cancellationToken);
    }

    public async Task DeleteImageAsync(string? imageUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return;
        }

        var blobKey = TryExtractBlobKey(imageUrl.Trim());
        if (string.IsNullOrWhiteSpace(blobKey))
        {
            return;
        }

        try
        {
            await EnsureContainerAsync(cancellationToken);
            var blobClient = _containerClient.GetBlobClient(blobKey);
            await blobClient.DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed deleting blob '{BlobKey}' from container '{ContainerName}'.", blobKey, _containerClient.Name);
        }
    }

    private async Task<StoredImageResult> UploadBlobAsync(
        string blobKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken)
    {
        await EnsureContainerAsync(cancellationToken);

        var blobClient = _containerClient.GetBlobClient(blobKey);
        await blobClient.UploadAsync(
            content,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
            },
            cancellationToken);

        var publicUrl = string.IsNullOrWhiteSpace(_options.AzureBlob.PublicBaseUrl)
            ? blobClient.Uri.ToString()
            : $"{_options.AzureBlob.PublicBaseUrl.TrimEnd('/')}/{blobKey}";

        return new StoredImageResult(publicUrl, blobKey);
    }

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_containerInitialized || !_options.AzureBlob.CreateContainerIfNotExists)
        {
            return;
        }

        await _containerInitLock.WaitAsync(cancellationToken);
        try
        {
            if (_containerInitialized)
            {
                return;
            }

            await _containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);
            _containerInitialized = true;
        }
        finally
        {
            _containerInitLock.Release();
        }
    }

    private string? TryExtractBlobKey(string imageUrl)
    {
        if (!string.IsNullOrWhiteSpace(_options.AzureBlob.PublicBaseUrl))
        {
            var customPrefix = _options.AzureBlob.PublicBaseUrl.TrimEnd('/') + "/";
            if (imageUrl.StartsWith(customPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(imageUrl[customPrefix.Length..]);
            }
        }

        var containerPrefix = _containerClient.Uri.ToString().TrimEnd('/') + "/";
        if (imageUrl.StartsWith(containerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var remainder = imageUrl[containerPrefix.Length..];
            var queryIndex = remainder.IndexOf('?', StringComparison.Ordinal);
            if (queryIndex >= 0)
            {
                remainder = remainder[..queryIndex];
            }
            return Uri.UnescapeDataString(remainder);
        }

        return null;
    }
}

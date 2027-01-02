namespace RestaurantOrdering.Application.Common.Interfaces;

public sealed record StoredBrochureAssetResult(string Url, string StorageKey, string ContentType);

public interface IBrochureAssetStorageService
{
    Task<StoredBrochureAssetResult> SaveBrochureAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);

    Task DeleteAssetAsync(string? assetUrl, CancellationToken cancellationToken);
}

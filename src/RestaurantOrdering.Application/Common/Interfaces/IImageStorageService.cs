namespace RestaurantOrdering.Application.Common.Interfaces;

public sealed record StoredImageResult(string Url, string StorageKey);

public interface IImageStorageService
{
    Task<StoredImageResult> SaveMenuItemImageAsync(
        Guid tenantId,
        Guid menuItemId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);

    Task<StoredImageResult> SaveTenantLogoAsync(
        Guid tenantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);

    Task DeleteImageAsync(string? imageUrl, CancellationToken cancellationToken);
}

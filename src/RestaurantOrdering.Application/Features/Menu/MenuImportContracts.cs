namespace RestaurantOrdering.Application.Features.Menu;

public sealed record MenuImportRowDto(
    int RowNumber,
    string CategoryName,
    string ItemName,
    string? Description,
    decimal? Price,
    string? Sku,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    bool IsAvailable,
    IReadOnlyList<string> ValidationErrors,
    bool IsDuplicate = false);

public sealed record MenuImportPreviewResponseDto(
    string FileName,
    string SourceType,
    string ExtractorUsed,
    bool RequiresManualReview,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<MenuImportRowDto> Rows);

public sealed record ConfirmMenuImportItemRequest(
    string CategoryName,
    string ItemName,
    decimal Price,
    string? Description = null,
    string? Sku = null,
    bool IsVegetarian = false,
    bool IsVegan = false,
    bool IsGlutenFree = false,
    bool IsSpicy = false,
    string? AllergenInfo = null,
    bool IsAvailable = true);

public sealed record ConfirmMenuImportRequest(
    IReadOnlyList<ConfirmMenuImportItemRequest> Items,
    string DuplicateStrategy = "skip",
    bool AutoCreateCategories = true);

public sealed record ConfirmMenuImportResultDto(
    int CategoriesCreated,
    int ItemsCreated,
    int ItemsUpdated,
    int ItemsSkipped,
    IReadOnlyList<string> Warnings);

public interface IMenuImportFileParser
{
    bool CanHandle(string extension, string contentType);

    Task<MenuImportPreviewResponseDto> ParseAsync(
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);
}

public interface IMenuImportService
{
    Task<MenuImportPreviewResponseDto> PreviewImportAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);

    Task<ConfirmMenuImportResultDto> ConfirmImportAsync(
        Guid tenantId,
        Guid restaurantId,
        ConfirmMenuImportRequest request,
        CancellationToken cancellationToken);
}

namespace RestaurantOrdering.Application.Features.Tables;

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record DiningAreaDto(
    Guid Id,
    Guid TenantId,
    Guid BranchId,
    string Name,
    int SortOrder,
    bool IsActive);

public sealed record CreateDiningAreaRequest(string Name, int SortOrder = 0);

public sealed record UpdateDiningAreaRequest(string Name, int SortOrder, bool IsActive);

public sealed record RestaurantTableDto(
    Guid Id,
    Guid TenantId,
    Guid BranchId,
    Guid? DiningAreaId,
    string? DiningAreaName,
    string TableNumber,
    int Capacity,
    bool IsActive,
    int ActiveQrTokenCount);

public sealed record CreateTableRequest(
    string TableNumber,
    int Capacity,
    Guid? DiningAreaId = null);

public sealed record UpdateTableRequest(
    string TableNumber,
    int Capacity,
    Guid? DiningAreaId,
    bool IsActive);

public sealed record QrTokenSummaryDto(
    Guid Id,
    Guid TableId,
    string TokenHint,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string? RevokedReason,
    bool IsActive);

public sealed record GenerateQrTokenRequest(int? ExpiresInDays = null, bool RevokeExisting = true);

public sealed record GeneratedQrTokenDto(
    QrTokenSummaryDto Token,
    string RawToken,
    string ScanUrl,
    string SvgMarkup);

public interface ITableQrService
{
    Task<IReadOnlyList<DiningAreaDto>> GetDiningAreasAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken);
    Task<DiningAreaDto> CreateDiningAreaAsync(Guid tenantId, Guid branchId, CreateDiningAreaRequest request, CancellationToken cancellationToken);
    Task<DiningAreaDto> UpdateDiningAreaAsync(Guid tenantId, Guid branchId, Guid areaId, UpdateDiningAreaRequest request, CancellationToken cancellationToken);

    Task<PagedResultDto<RestaurantTableDto>> GetTablesAsync(
        Guid tenantId,
        Guid branchId,
        string? search,
        Guid? areaId,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<RestaurantTableDto> CreateTableAsync(Guid tenantId, Guid branchId, CreateTableRequest request, CancellationToken cancellationToken);
    Task<RestaurantTableDto> UpdateTableAsync(Guid tenantId, Guid branchId, Guid tableId, UpdateTableRequest request, CancellationToken cancellationToken);
    Task DeactivateTableAsync(Guid tenantId, Guid branchId, Guid tableId, CancellationToken cancellationToken);

    Task<IReadOnlyList<QrTokenSummaryDto>> GetQrTokensAsync(Guid tenantId, Guid branchId, Guid tableId, CancellationToken cancellationToken);
    Task<GeneratedQrTokenDto> GenerateQrTokenAsync(Guid tenantId, Guid branchId, Guid tableId, GenerateQrTokenRequest request, CancellationToken cancellationToken);
    Task RevokeQrTokenAsync(Guid tenantId, Guid branchId, Guid tableId, Guid tokenId, CancellationToken cancellationToken);
    Task<string> RotateAndExportSvgAsync(Guid tenantId, Guid branchId, Guid tableId, CancellationToken cancellationToken);
}

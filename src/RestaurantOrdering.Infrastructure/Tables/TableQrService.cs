using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QRCoder;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Tables;

public sealed class TableQrService : ITableQrService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly QrOptions _qrOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TableQrService> _logger;

    public TableQrService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        IOptions<QrOptions> qrOptions,
        TimeProvider timeProvider,
        ILogger<TableQrService> logger)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _qrOptions = qrOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DiningAreaDto>> GetDiningAreasAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        return await _dbContext.DiningAreas
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.RestaurantBranchId == branchId)
            .OrderBy(a => a.SortOrder)
            .ThenBy(a => a.Name)
            .Select(a => new DiningAreaDto(a.Id, a.TenantId, a.RestaurantBranchId, a.Name, a.SortOrder, a.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<DiningAreaDto> CreateDiningAreaAsync(
        Guid tenantId,
        Guid branchId,
        CreateDiningAreaRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var trimmedName = request.Name.Trim();
        var duplicate = await _dbContext.DiningAreas
            .AsNoTracking()
            .AnyAsync(
                a => a.RestaurantBranchId == branchId && a.Name.ToLower() == trimmedName.ToLower(),
                cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Dining area '{trimmedName}' already exists in this branch.");
        }

        var area = new DiningArea(tenantId, branchId, trimmedName, request.SortOrder);
        _dbContext.DiningAreas.Add(area);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DiningAreaDto(area.Id, area.TenantId, area.RestaurantBranchId, area.Name, area.SortOrder, area.IsActive);
    }

    public async Task<DiningAreaDto> UpdateDiningAreaAsync(
        Guid tenantId,
        Guid branchId,
        Guid areaId,
        UpdateDiningAreaRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var area = await _dbContext.DiningAreas
            .FirstOrDefaultAsync(
                a => a.Id == areaId && a.TenantId == tenantId && a.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("DiningArea", areaId);

        var trimmedName = request.Name.Trim();
        var duplicate = await _dbContext.DiningAreas
            .AsNoTracking()
            .AnyAsync(
                a => a.RestaurantBranchId == branchId && a.Id != areaId && a.Name.ToLower() == trimmedName.ToLower(),
                cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Dining area '{trimmedName}' already exists in this branch.");
        }

        area.Update(trimmedName, request.SortOrder, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DiningAreaDto(area.Id, area.TenantId, area.RestaurantBranchId, area.Name, area.SortOrder, area.IsActive);
    }

    public async Task<PagedResultDto<RestaurantTableDto>> GetTablesAsync(
        Guid tenantId,
        Guid branchId,
        string? search,
        Guid? areaId,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var utcNow = _timeProvider.GetUtcNow();

        var query = _dbContext.RestaurantTables
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId && t.RestaurantBranchId == branchId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t => t.TableNumber.ToLower().Contains(term));
        }

        if (areaId.HasValue)
        {
            query = query.Where(t => t.DiningAreaId == areaId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(t => t.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(t => t.TableNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new RestaurantTableDto(
                t.Id,
                t.TenantId,
                t.RestaurantBranchId,
                t.DiningAreaId,
                t.DiningAreaId.HasValue
                    ? _dbContext.DiningAreas
                        .Where(a => a.Id == t.DiningAreaId.Value)
                        .Select(a => a.Name)
                        .FirstOrDefault()
                    : null,
                t.TableNumber,
                t.Capacity,
                t.IsActive,
                _dbContext.QrCodeTokens.Count(q =>
                    q.RestaurantTableId == t.Id &&
                    q.RevokedAtUtc == null &&
                    (q.ExpiresAtUtc == null || q.ExpiresAtUtc > utcNow))))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<RestaurantTableDto>(items, totalCount, page, pageSize);
    }

    public async Task<RestaurantTableDto> CreateTableAsync(
        Guid tenantId,
        Guid branchId,
        CreateTableRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        string? areaName = null;
        if (request.DiningAreaId.HasValue)
        {
            areaName = await _dbContext.DiningAreas
                .AsNoTracking()
                .Where(a => a.Id == request.DiningAreaId.Value && a.TenantId == tenantId && a.RestaurantBranchId == branchId)
                .Select(a => a.Name)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("DiningArea", request.DiningAreaId.Value);
        }

        var trimmedNumber = request.TableNumber.Trim();
        var duplicate = await _dbContext.RestaurantTables
            .AsNoTracking()
            .AnyAsync(
                t => t.RestaurantBranchId == branchId && t.TableNumber.ToLower() == trimmedNumber.ToLower(),
                cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Table '{trimmedNumber}' already exists in this branch.");
        }

        var table = new RestaurantTable(tenantId, branchId, trimmedNumber, request.Capacity, request.DiningAreaId);
        _dbContext.RestaurantTables.Add(table);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RestaurantTableDto(
            table.Id,
            table.TenantId,
            table.RestaurantBranchId,
            table.DiningAreaId,
            areaName,
            table.TableNumber,
            table.Capacity,
            table.IsActive,
            0);
    }

    public async Task<RestaurantTableDto> UpdateTableAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        UpdateTableRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var table = await _dbContext.RestaurantTables
            .FirstOrDefaultAsync(
                t => t.Id == tableId && t.TenantId == tenantId && t.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("RestaurantTable", tableId);

        string? areaName = null;
        if (request.DiningAreaId.HasValue)
        {
            areaName = await _dbContext.DiningAreas
                .AsNoTracking()
                .Where(a => a.Id == request.DiningAreaId.Value && a.TenantId == tenantId && a.RestaurantBranchId == branchId)
                .Select(a => a.Name)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("DiningArea", request.DiningAreaId.Value);
        }

        var trimmedNumber = request.TableNumber.Trim();
        var duplicate = await _dbContext.RestaurantTables
            .AsNoTracking()
            .AnyAsync(
                t => t.RestaurantBranchId == branchId && t.Id != tableId && t.TableNumber.ToLower() == trimmedNumber.ToLower(),
                cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Table '{trimmedNumber}' already exists in this branch.");
        }

        table.Update(trimmedNumber, request.Capacity, request.DiningAreaId, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var utcNow = _timeProvider.GetUtcNow();
        var activeQrCount = await _dbContext.QrCodeTokens
            .AsNoTracking()
            .CountAsync(
                q => q.RestaurantTableId == table.Id &&
                     q.RevokedAtUtc == null &&
                     (q.ExpiresAtUtc == null || q.ExpiresAtUtc > utcNow),
                cancellationToken);

        return new RestaurantTableDto(
            table.Id,
            table.TenantId,
            table.RestaurantBranchId,
            table.DiningAreaId,
            areaName,
            table.TableNumber,
            table.Capacity,
            table.IsActive,
            activeQrCount);
    }

    public async Task DeactivateTableAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var table = await _dbContext.RestaurantTables
            .FirstOrDefaultAsync(
                t => t.Id == tableId && t.TenantId == tenantId && t.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("RestaurantTable", tableId);

        var utcNow = _timeProvider.GetUtcNow();
        table.Deactivate();

        var activeTokens = await _dbContext.QrCodeTokens
            .Where(q => q.RestaurantTableId == table.Id && q.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(utcNow, "table_deactivated");
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<QrTokenSummaryDto>> GetQrTokensAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var tableExists = await _dbContext.RestaurantTables
            .AsNoTracking()
            .AnyAsync(t => t.Id == tableId && t.TenantId == tenantId && t.RestaurantBranchId == branchId, cancellationToken);

        if (!tableExists)
        {
            throw new NotFoundException("RestaurantTable", tableId);
        }

        var utcNow = _timeProvider.GetUtcNow();
        var rows = await _dbContext.QrCodeTokens
            .AsNoTracking()
            .Where(q => q.RestaurantTableId == tableId && q.TenantId == tenantId && q.RestaurantBranchId == branchId)
            .OrderByDescending(q => q.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return rows
            .Select(q => new QrTokenSummaryDto(
                q.Id,
                q.RestaurantTableId,
                q.TokenHint,
                q.CreatedAtUtc,
                q.ExpiresAtUtc,
                q.RevokedAtUtc,
                q.RevokedReason,
                q.IsActive(utcNow)))
            .ToList();
    }

    public async Task<GeneratedQrTokenDto> GenerateQrTokenAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        GenerateQrTokenRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var table = await _dbContext.RestaurantTables
            .AsNoTracking()
            .FirstOrDefaultAsync(
                t => t.Id == tableId && t.TenantId == tenantId && t.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("RestaurantTable", tableId);

        if (!table.IsActive)
        {
            throw new ConflictException("Cannot generate QR token for an inactive table.");
        }

        var utcNow = _timeProvider.GetUtcNow();
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (request.RevokeExisting)
        {
            var activeTokens = await _dbContext.QrCodeTokens
                .Where(q => q.RestaurantTableId == tableId && q.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var existing in activeTokens)
            {
                existing.Revoke(utcNow, "rotated");
            }
        }

        var rawToken = OpaqueTokenGenerator.GenerateHighEntropyToken();
        var tokenHash = OpaqueTokenGenerator.ComputeSha256Hex(rawToken);
        var tokenHint = OpaqueTokenGenerator.CreateHint(rawToken);
        DateTimeOffset? expiresAtUtc = request.ExpiresInDays.HasValue
            ? utcNow.AddDays(request.ExpiresInDays.Value)
            : null;

        var qrToken = new QrCodeToken(tenantId, branchId, tableId, tokenHash, tokenHint, expiresAtUtc);
        _dbContext.QrCodeTokens.Add(qrToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var baseUrl = _qrOptions.WebScanBaseUrl.TrimEnd('/');
        var scanUrl = $"{baseUrl}/scan?token={Uri.EscapeDataString(rawToken)}";
        var svgMarkup = BuildSvg(scanUrl);

        _logger.LogInformation(
            "Generated QR token {QrTokenId} ({TokenHint}) for table {TableId} in branch {BranchId}",
            qrToken.Id,
            qrToken.TokenHint,
            tableId,
            branchId);

        var summary = new QrTokenSummaryDto(
            qrToken.Id,
            qrToken.RestaurantTableId,
            qrToken.TokenHint,
            qrToken.CreatedAtUtc,
            qrToken.ExpiresAtUtc,
            qrToken.RevokedAtUtc,
            qrToken.RevokedReason,
            qrToken.IsActive(utcNow));

        return new GeneratedQrTokenDto(summary, rawToken, scanUrl, svgMarkup);
    }

    public async Task RevokeQrTokenAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        Guid tokenId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var token = await _dbContext.QrCodeTokens
            .FirstOrDefaultAsync(
                q => q.Id == tokenId &&
                     q.RestaurantTableId == tableId &&
                     q.RestaurantBranchId == branchId &&
                     q.TenantId == tenantId,
                cancellationToken)
            ?? throw new NotFoundException("QrCodeToken", tokenId);

        token.Revoke(_timeProvider.GetUtcNow(), "revoked_by_admin");
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Revoked QR token {QrTokenId} for table {TableId}", tokenId, tableId);
    }

    public async Task<string> RotateAndExportSvgAsync(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var generated = await GenerateQrTokenAsync(
            tenantId,
            branchId,
            tableId,
            new GenerateQrTokenRequest(ExpiresInDays: null, RevokeExisting: true),
            cancellationToken);

        return generated.SvgMarkup;
    }

    private static string BuildSvg(string scanUrl)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(scanUrl, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(6);
    }
}

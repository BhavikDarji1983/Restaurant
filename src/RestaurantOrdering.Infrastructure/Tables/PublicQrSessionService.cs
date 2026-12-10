using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tables;

public sealed class PublicQrSessionService : IPublicQrSessionService
{
    private readonly AppDbContext _dbContext;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PublicQrSessionService> _logger;

    public PublicQrSessionService(
        AppDbContext dbContext,
        TimeProvider timeProvider,
        ILogger<PublicQrSessionService> logger)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<QrResolveResponseDto> ResolveQrAsync(
        ResolveQrRequest request,
        CancellationToken cancellationToken)
    {
        var rawQrToken = ExtractRawToken(request.Token);
        var tokenHash = OpaqueTokenGenerator.ComputeSha256Hex(rawQrToken);
        var utcNow = _timeProvider.GetUtcNow();

        var resolved = await (
            from qr in _dbContext.QrCodeTokens.AsNoTracking()
            join table in _dbContext.RestaurantTables.AsNoTracking() on qr.RestaurantTableId equals table.Id
            join branch in _dbContext.RestaurantBranches.AsNoTracking() on table.RestaurantBranchId equals branch.Id
            join restaurant in _dbContext.Restaurants.AsNoTracking() on branch.RestaurantId equals restaurant.Id
            join tenant in _dbContext.Tenants.AsNoTracking() on restaurant.TenantId equals tenant.Id
            join settings in _dbContext.RestaurantSettings.AsNoTracking() on restaurant.Id equals settings.RestaurantId into settingsJoin
            from settings in settingsJoin.DefaultIfEmpty()
            where qr.TokenHash == tokenHash
            select new
            {
                Qr = qr,
                Table = table,
                Branch = branch,
                Restaurant = restaurant,
                Tenant = tenant,
                Settings = settings
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (resolved is null ||
            !resolved.Qr.IsActive(utcNow) ||
            !resolved.Table.IsActive ||
            !resolved.Branch.IsActive ||
            !resolved.Restaurant.IsActive ||
            !resolved.Tenant.IsActive)
        {
            throw new UnauthorizedAccessException("QR code is invalid, expired, or no longer active.");
        }

        var currencyCode = resolved.Settings?.CurrencyCode ?? "INR";
        var taxRate = resolved.Settings?.TaxRatePercent ?? 0m;
        var serviceCharge = resolved.Settings?.ServiceChargePercent ?? 0m;
        var expiryMinutes = resolved.Settings?.QrSessionExpiryMinutes ?? 180;

        if (!string.IsNullOrWhiteSpace(request.ExistingSessionToken))
        {
            var existingHash = OpaqueTokenGenerator.ComputeSha256Hex(request.ExistingSessionToken.Trim());
            var existingSession = await _dbContext.CustomerSessions
                .FirstOrDefaultAsync(
                    s => s.SessionTokenHash == existingHash &&
                         s.RestaurantTableId == resolved.Table.Id &&
                         s.QrCodeTokenId == resolved.Qr.Id,
                    cancellationToken);

            if (existingSession is not null && existingSession.IsActive(utcNow))
            {
                existingSession.Touch(utcNow);
                await _dbContext.SaveChangesAsync(cancellationToken);

                return new QrResolveResponseDto(
                    request.ExistingSessionToken.Trim(),
                    existingSession.ExpiresAtUtc,
                    resolved.Restaurant.Name,
                    resolved.Branch.Name,
                    resolved.Table.TableNumber,
                    currencyCode,
                    taxRate,
                    serviceCharge);
            }
        }

        var rawSessionToken = OpaqueTokenGenerator.GenerateHighEntropyToken();
        var sessionHash = OpaqueTokenGenerator.ComputeSha256Hex(rawSessionToken);
        var expiresAtUtc = utcNow.AddMinutes(expiryMinutes);

        var session = new CustomerSession(
            resolved.Tenant.Id,
            resolved.Restaurant.Id,
            resolved.Branch.Id,
            resolved.Table.Id,
            resolved.Qr.Id,
            sessionHash,
            utcNow,
            expiresAtUtc);

        _dbContext.CustomerSessions.Add(session);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Started customer session {SessionId} for branch {BranchId}, table {TableId}",
            session.Id,
            resolved.Branch.Id,
            resolved.Table.Id);

        return new QrResolveResponseDto(
            rawSessionToken,
            session.ExpiresAtUtc,
            resolved.Restaurant.Name,
            resolved.Branch.Name,
            resolved.Table.TableNumber,
            currencyCode,
            taxRate,
            serviceCharge);
    }

    public async Task<GuestSessionInfoDto> GetCurrentSessionAsync(
        string rawSessionToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawSessionToken))
        {
            throw new UnauthorizedAccessException("Guest session token is required.");
        }

        var sessionHash = OpaqueTokenGenerator.ComputeSha256Hex(rawSessionToken.Trim());
        var utcNow = _timeProvider.GetUtcNow();

        var data = await (
            from session in _dbContext.CustomerSessions
            join qr in _dbContext.QrCodeTokens.AsNoTracking() on session.QrCodeTokenId equals qr.Id
            join table in _dbContext.RestaurantTables.AsNoTracking() on session.RestaurantTableId equals table.Id
            join branch in _dbContext.RestaurantBranches.AsNoTracking() on session.RestaurantBranchId equals branch.Id
            join restaurant in _dbContext.Restaurants.AsNoTracking() on session.RestaurantId equals restaurant.Id
            join tenant in _dbContext.Tenants.AsNoTracking() on session.TenantId equals tenant.Id
            join settings in _dbContext.RestaurantSettings.AsNoTracking() on restaurant.Id equals settings.RestaurantId into settingsJoin
            from settings in settingsJoin.DefaultIfEmpty()
            where session.SessionTokenHash == sessionHash
            select new
            {
                Session = session,
                Qr = qr,
                Table = table,
                Branch = branch,
                Restaurant = restaurant,
                Tenant = tenant,
                Settings = settings
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (data is null ||
            !data.Session.IsActive(utcNow) ||
            !data.Qr.IsActive(utcNow) ||
            !data.Table.IsActive ||
            !data.Branch.IsActive ||
            !data.Restaurant.IsActive ||
            !data.Tenant.IsActive)
        {
            throw new UnauthorizedAccessException("Guest session is invalid, expired, or no longer active.");
        }

        data.Session.Touch(utcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new GuestSessionInfoDto(
            data.Session.Id,
            data.Session.ExpiresAtUtc,
            data.Session.LastActivityAtUtc,
            data.Restaurant.Name,
            data.Branch.Name,
            data.Table.TableNumber,
            data.Settings?.CurrencyCode ?? "INR",
            data.Settings?.TaxRatePercent ?? 0m,
            data.Settings?.ServiceChargePercent ?? 0m);
    }

    public async Task CloseSessionAsync(string rawSessionToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawSessionToken))
        {
            return;
        }

        var sessionHash = OpaqueTokenGenerator.ComputeSha256Hex(rawSessionToken.Trim());
        var session = await _dbContext.CustomerSessions
            .FirstOrDefaultAsync(s => s.SessionTokenHash == sessionHash, cancellationToken);

        if (session is not null && !session.IsClosed)
        {
            session.Close(_timeProvider.GetUtcNow());
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static string ExtractRawToken(string input)
    {
        var trimmed = input.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in query)
            {
                var parts = pair.Split('=', 2);
                if (parts.Length == 2 &&
                    string.Equals(parts[0], "token", StringComparison.OrdinalIgnoreCase))
                {
                    return Uri.UnescapeDataString(parts[1]).Trim();
                }
            }
        }

        return trimmed;
    }
}

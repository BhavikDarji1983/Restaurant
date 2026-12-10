using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tables;

public sealed record ResolvedGuestSessionContext(
    CustomerSession Session,
    Tenant Tenant,
    Restaurant Restaurant,
    RestaurantBranch Branch,
    RestaurantTable Table,
    RestaurantSettings? Settings);

public interface IGuestSessionResolver
{
    Task<ResolvedGuestSessionContext> ResolveActiveSessionAsync(
        string rawSessionToken,
        bool touchSession,
        CancellationToken cancellationToken);
}

public sealed class GuestSessionResolver : IGuestSessionResolver
{
    private readonly AppDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public GuestSessionResolver(AppDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<ResolvedGuestSessionContext> ResolveActiveSessionAsync(
        string rawSessionToken,
        bool touchSession,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawSessionToken))
        {
            throw new UnauthorizedAccessException("Guest session token is required.");
        }

        var sessionHash = OpaqueTokenGenerator.ComputeSha256Hex(rawSessionToken.Trim());
        var utcNow = _timeProvider.GetUtcNow();

        var sessionQuery = touchSession
            ? _dbContext.CustomerSessions
            : _dbContext.CustomerSessions.AsNoTracking();

        var data = await (
            from session in sessionQuery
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

        if (touchSession)
        {
            data.Session.Touch(utcNow);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new ResolvedGuestSessionContext(
            data.Session,
            data.Tenant,
            data.Restaurant,
            data.Branch,
            data.Table,
            data.Settings);
    }
}

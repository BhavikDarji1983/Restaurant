using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tenants;

public interface ITenantScopeGuard
{
    Task EnsureTenantAccessAsync(Guid tenantId, CancellationToken cancellationToken);
    Task EnsureTenantOwnerAsync(Guid tenantId, CancellationToken cancellationToken);
    Task EnsureBranchAccessAsync(Guid tenantId, Guid branchId, bool requireManagerOrAbove, CancellationToken cancellationToken);
}

public sealed class TenantScopeGuard : ITenantScopeGuard
{
    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;

    public TenantScopeGuard(AppDbContext dbContext, ICurrentUserService currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task EnsureTenantAccessAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Authentication is required.");
        }

        var actor = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == _currentUser.UserId.Value)
            .Select(u => new { u.IsActive, u.TenantId })
            .FirstOrDefaultAsync(cancellationToken);

        if (actor is null || !actor.IsActive)
        {
            throw new UnauthorizedAccessException("Authenticated user is no longer active.");
        }

        if (!_currentUser.IsPlatformAdmin && actor.TenantId != tenantId)
        {
            throw new ForbiddenException("Cross-tenant access is denied.");
        }

        var tenantActive = await _dbContext.Tenants
            .AsNoTracking()
            .AnyAsync(t => t.Id == tenantId && t.IsActive, cancellationToken);

        if (!tenantActive)
        {
            throw new ForbiddenException("Tenant is inactive or unavailable.");
        }
    }

    public async Task EnsureTenantOwnerAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await EnsureTenantAccessAsync(tenantId, cancellationToken);

        if (!_currentUser.IsPlatformAdmin && !_currentUser.IsTenantOwner)
        {
            throw new ForbiddenException("Only tenant owners or platform admins can perform this action.");
        }
    }

    public async Task EnsureBranchAccessAsync(
        Guid tenantId,
        Guid branchId,
        bool requireManagerOrAbove,
        CancellationToken cancellationToken)
    {
        await EnsureTenantAccessAsync(tenantId, cancellationToken);

        var branchExistsInTenant = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .AnyAsync(b => b.Id == branchId && b.TenantId == tenantId && b.IsActive, cancellationToken);

        if (!branchExistsInTenant)
        {
            throw new ForbiddenException("Branch is not accessible under this tenant.");
        }

        if (_currentUser.IsPlatformAdmin || _currentUser.IsTenantOwner)
        {
            return;
        }

        if (requireManagerOrAbove && !_currentUser.Roles.Contains(AppRoles.BranchManager))
        {
            throw new ForbiddenException("Manager or owner role is required.");
        }

        var isAssigned = await _dbContext.BranchUserAssignments
            .AsNoTracking()
            .AnyAsync(
                a => a.UserId == _currentUser.UserId!.Value &&
                     a.TenantId == tenantId &&
                     a.RestaurantBranchId == branchId &&
                     a.IsActive,
                cancellationToken);

        if (!isAssigned)
        {
            throw new ForbiddenException("Access to an unassigned branch is denied.");
        }
    }
}

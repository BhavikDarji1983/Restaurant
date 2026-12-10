using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Infrastructure.Identity;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tenants;

public sealed class TenantAccessService : ITenantAccessService
{
    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public TenantAccessService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<BranchSummaryDto>> GetTenantBranchesAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        await EnsureTenantAccessAsync(tenantId, cancellationToken);

        var query = _dbContext.RestaurantBranches
            .AsNoTracking()
            .Where(b => b.TenantId == tenantId);

        if (!_currentUser.IsPlatformAdmin && !_currentUser.IsTenantOwner)
        {
            var userId = _currentUser.UserId!.Value;
            query = query.Where(b => _dbContext.BranchUserAssignments
                .Any(a => a.UserId == userId && a.RestaurantBranchId == b.Id && a.TenantId == tenantId && a.IsActive));
        }

        return await query
            .OrderBy(b => b.Name)
            .Select(b => new BranchSummaryDto(
                b.Id,
                b.TenantId,
                b.RestaurantId,
                b.Name,
                b.Code,
                b.TimeZoneId,
                b.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StaffMemberDto>> GetBranchStaffAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        await EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var assignedUserIds = await _dbContext.BranchUserAssignments
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.RestaurantBranchId == branchId && a.IsActive)
            .Select(a => a.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (assignedUserIds.Count == 0)
        {
            return [];
        }

        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && assignedUserIds.Contains(u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.Email, u.FullName, u.IsActive })
            .ToListAsync(cancellationToken);

        var rolesByUser = await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => assignedUserIds.Contains(ur.UserId))
            .Join(
                _dbContext.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (ur, r) => new { ur.UserId, RoleName = r.Name! })
            .ToListAsync(cancellationToken);

        var branchesByUser = await _dbContext.BranchUserAssignments
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.IsActive && assignedUserIds.Contains(a.UserId))
            .Select(a => new { a.UserId, a.RestaurantBranchId })
            .ToListAsync(cancellationToken);

        var roleLookup = rolesByUser.ToLookup(x => x.UserId, x => x.RoleName);
        var branchLookup = branchesByUser.ToLookup(x => x.UserId, x => x.RestaurantBranchId);

        return users
            .Select(u => new StaffMemberDto(
                u.Id,
                u.Email ?? string.Empty,
                u.FullName,
                u.IsActive,
                roleLookup[u.Id].OrderBy(r => r).ToArray(),
                branchLookup[u.Id].Distinct().ToArray()))
            .ToList();
    }

    public async Task<StaffMemberDto> CreateStaffUserAsync(
        Guid tenantId,
        CreateStaffUserRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureTenantAccessAsync(tenantId, cancellationToken);

        if (!_currentUser.IsPlatformAdmin && !_currentUser.IsTenantOwner)
        {
            throw new ForbiddenException("Only tenant owners or platform admins can create staff users.");
        }

        var distinctBranchIds = request.BranchIds.Distinct().ToArray();
        if (distinctBranchIds.Length > 0)
        {
            var validBranchCount = await _dbContext.RestaurantBranches
                .AsNoTracking()
                .CountAsync(
                    b => b.TenantId == tenantId && distinctBranchIds.Contains(b.Id) && b.IsActive,
                    cancellationToken);

            if (validBranchCount != distinctBranchIds.Length)
            {
                throw new ForbiddenException("One or more branches do not belong to the active tenant.");
            }
        }

        var normalizedEmail = _userManager.NormalizeEmail(request.Email.Trim());
        var emailExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException("A user with this email already exists.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var user = new ApplicationUser
        {
            UserName = request.Email.Trim().ToLowerInvariant(),
            Email = request.Email.Trim().ToLowerInvariant(),
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            TenantId = tenantId,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            var errorMap = new Dictionary<string, string[]>
            {
                ["Password"] = createResult.Errors.Select(e => e.Description).ToArray()
            };
            throw new AppValidationException(errorMap);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, request.Role);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException("Failed to assign role to newly created user.");
        }

        foreach (var branchId in distinctBranchIds)
        {
            _dbContext.BranchUserAssignments.Add(new BranchUserAssignment(tenantId, branchId, user.Id));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new StaffMemberDto(
            user.Id,
            user.Email,
            user.FullName,
            user.IsActive,
            [request.Role],
            distinctBranchIds);
    }

    public async Task UpdateBranchAssignmentAsync(
        Guid tenantId,
        Guid branchId,
        Guid userId,
        UpdateBranchAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureTenantAccessAsync(tenantId, cancellationToken);

        if (!_currentUser.IsPlatformAdmin && !_currentUser.IsTenantOwner)
        {
            throw new ForbiddenException("Only tenant owners or platform admins can manage branch assignments.");
        }

        var branchExists = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .AnyAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken);

        if (!branchExists)
        {
            throw new NotFoundException("RestaurantBranch", branchId);
        }

        var targetUserExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == userId && u.TenantId == tenantId, cancellationToken);

        if (!targetUserExists)
        {
            throw new ForbiddenException("Target user does not belong to this tenant.");
        }

        var assignment = await _dbContext.BranchUserAssignments
            .FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.RestaurantBranchId == branchId && a.UserId == userId,
                cancellationToken);

        if (assignment is null)
        {
            if (!request.IsActive)
            {
                return;
            }

            assignment = new BranchUserAssignment(tenantId, branchId, userId);
            _dbContext.BranchUserAssignments.Add(assignment);
        }
        else if (request.IsActive)
        {
            assignment.Activate();
        }
        else
        {
            assignment.Deactivate();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureTenantAccessAsync(Guid tenantId, CancellationToken cancellationToken)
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

    private async Task EnsureBranchAccessAsync(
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

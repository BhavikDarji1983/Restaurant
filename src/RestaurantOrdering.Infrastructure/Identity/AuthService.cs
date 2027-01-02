using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService jwtTokenService,
        TimeProvider timeProvider,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = _userManager.NormalizeEmail(request.Email.Trim());
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("Invalid credentials.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Login attempt rejected for locked out user {UserId}", user.Id);
            throw new UnauthorizedAccessException("Account is temporarily locked.");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedAccessException("Invalid credentials.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        await EnsureTenantActiveIfScopedAsync(user.TenantId, cancellationToken);

        var utcNow = _timeProvider.GetUtcNow();
        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        var (accessToken, accessExpiresAtUtc) = _jwtTokenService.CreateAccessToken(user, roles, utcNow);
        var (rawRefresh, refreshHash, refreshExpiresAtUtc) = _jwtTokenService.CreateRefreshToken(utcNow);

        var refreshTokenEntity = new UserRefreshToken(
            user.Id,
            user.TenantId,
            Guid.NewGuid(),
            refreshHash,
            refreshExpiresAtUtc);

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var profile = await BuildUserProfileAsync(user, roles, cancellationToken);
        _logger.LogInformation("User {UserId} authenticated for tenant {TenantId}", user.Id, user.TenantId);

        return new AuthResponseDto(
            accessToken,
            accessExpiresAtUtc,
            rawRefresh,
            refreshExpiresAtUtc,
            profile);
    }

    public async Task<AuthResponseDto> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var tokenHash = _jwtTokenService.HashRefreshToken(request.RefreshToken.Trim());
        var utcNow = _timeProvider.GetUtcNow();

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var existingToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedAccessException("Invalid refresh token.");
        }

        if (existingToken.IsRevoked)
        {
            var familyTokens = await _dbContext.RefreshTokens
                .Where(t => t.FamilyId == existingToken.FamilyId && t.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var activeToken in familyTokens)
            {
                activeToken.Revoke(utcNow, "refresh_token_reuse_detected");
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogWarning(
                "Refresh token reuse detected for user {UserId} in family {FamilyId}; revoked active family tokens",
                existingToken.UserId,
                existingToken.FamilyId);

            throw new UnauthorizedAccessException("Refresh token is no longer valid.");
        }

        if (existingToken.IsExpired(utcNow))
        {
            existingToken.Revoke(utcNow, "expired");
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new UnauthorizedAccessException("Refresh token has expired.");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == existingToken.UserId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("User is inactive.");
        }

        await EnsureTenantActiveIfScopedAsync(user.TenantId, cancellationToken);

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        var (accessToken, accessExpiresAtUtc) = _jwtTokenService.CreateAccessToken(user, roles, utcNow);
        var (newRawRefresh, newRefreshHash, newRefreshExpiresAtUtc) = _jwtTokenService.CreateRefreshToken(utcNow);

        existingToken.Revoke(utcNow, "rotated", newRefreshHash);

        var rotatedToken = new UserRefreshToken(
            user.Id,
            user.TenantId,
            existingToken.FamilyId,
            newRefreshHash,
            newRefreshExpiresAtUtc);

        _dbContext.RefreshTokens.Add(rotatedToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var profile = await BuildUserProfileAsync(user, roles, cancellationToken);

        return new AuthResponseDto(
            accessToken,
            accessExpiresAtUtc,
            newRawRefresh,
            newRefreshExpiresAtUtc,
            profile);
    }

    public async Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken cancellationToken)
    {
        var utcNow = _timeProvider.GetUtcNow();

        if (request.RevokeAllSessions)
        {
            var activeTokens = await _dbContext.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in activeTokens)
            {
                token.Revoke(utcNow, "user_logout_all");
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Revoked all active refresh sessions for user {UserId}", userId);
            return;
        }

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var tokenHash = _jwtTokenService.HashRefreshToken(request.RefreshToken.Trim());
        var matchingToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.UserId == userId, cancellationToken);

        if (matchingToken is not null && !matchingToken.IsRevoked)
        {
            matchingToken.Revoke(utcNow, "user_logout");
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("User {UserId} logged out", userId);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("User is not active.");
        }

        var roles = await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(
                _dbContext.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (_, r) => r.Name!)
            .OrderBy(r => r)
            .ToArrayAsync(cancellationToken);

        return await BuildUserProfileAsync(user, roles, cancellationToken);
    }

    public async Task<CurrentUserDto> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("User is not active.");
        }

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? null
            : request.PhoneNumber.Trim();
        user.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _dbContext.SaveChangesAsync(cancellationToken);

        var roles = await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(
                _dbContext.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (_, r) => r.Name!)
            .OrderBy(r => r)
            .ToArrayAsync(cancellationToken);

        _logger.LogInformation("Updated profile for user {UserId}", userId);
        return await BuildUserProfileAsync(user, roles, cancellationToken);
    }

    private async Task EnsureTenantActiveIfScopedAsync(Guid? tenantId, CancellationToken cancellationToken)
    {
        if (!tenantId.HasValue)
        {
            return;
        }

        var isTenantActive = await _dbContext.Tenants
            .AsNoTracking()
            .AnyAsync(t => t.Id == tenantId.Value && t.IsActive, cancellationToken);

        if (!isTenantActive)
        {
            throw new UnauthorizedAccessException("Tenant is inactive.");
        }
    }

    private async Task<CurrentUserDto> BuildUserProfileAsync(
        ApplicationUser user,
        IReadOnlyList<string> roles,
        CancellationToken cancellationToken)
    {
        string? tenantName = null;
        if (user.TenantId.HasValue)
        {
            tenantName = await _dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Id == user.TenantId.Value)
                .Select(t => t.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var assignedBranches = await _dbContext.BranchUserAssignments
            .AsNoTracking()
            .Where(a => a.UserId == user.Id && a.IsActive)
            .Join(
                _dbContext.RestaurantBranches.AsNoTracking().Where(b => b.IsActive),
                a => a.RestaurantBranchId,
                b => b.Id,
                (_, b) => b)
            .OrderBy(b => b.Name)
            .Select(b => new AssignedBranchDto(b.Id, b.RestaurantId, b.Name, b.Code))
            .ToListAsync(cancellationToken);

        return new CurrentUserDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.TenantId,
            tenantName,
            roles,
            assignedBranches,
            user.PhoneNumber);
    }
}

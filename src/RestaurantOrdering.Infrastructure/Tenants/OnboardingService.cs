using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Identity;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tenants;

public sealed class OnboardingService : IOnboardingService
{
    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OnboardingService> _logger;

    public OnboardingService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService jwtTokenService,
        TimeProvider timeProvider,
        ILogger<OnboardingService> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<AuthResponseDto> RegisterTenantAsync(
        RegisterTenantRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = request.TenantSlug.Trim().ToLowerInvariant();
        var slugExists = await _dbContext.Tenants
            .AsNoTracking()
            .AnyAsync(t => t.Slug == normalizedSlug, cancellationToken);

        if (slugExists)
        {
            throw new ConflictException($"Tenant slug '{normalizedSlug}' is already taken.");
        }

        var normalizedEmail = _userManager.NormalizeEmail(request.OwnerEmail.Trim());
        var emailExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var tenant = new Tenant(request.TenantName, normalizedSlug);
        _dbContext.Tenants.Add(tenant);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var restaurant = new Restaurant(tenant.Id, request.RestaurantName, normalizedSlug);
        _dbContext.Restaurants.Add(restaurant);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var settings = new RestaurantSettings(
            tenant.Id,
            restaurant.Id,
            request.CurrencyCode);
        _dbContext.RestaurantSettings.Add(settings);

        var branch = new RestaurantBranch(
            tenant.Id,
            restaurant.Id,
            request.BranchName,
            request.BranchCode,
            request.TimeZoneId);
        _dbContext.RestaurantBranches.Add(branch);

        var owner = new ApplicationUser
        {
            UserName = request.OwnerEmail.Trim().ToLowerInvariant(),
            Email = request.OwnerEmail.Trim().ToLowerInvariant(),
            EmailConfirmed = true,
            FullName = request.OwnerFullName.Trim(),
            TenantId = tenant.Id,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(owner, request.OwnerPassword);
        if (!createResult.Succeeded)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["OwnerPassword"] = createResult.Errors.Select(e => e.Description).ToArray()
            });
        }

        var roleResult = await _userManager.AddToRoleAsync(owner, AppRoles.TenantOwner);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException("Failed assigning TenantOwner role during onboarding.");
        }

        var utcNow = _timeProvider.GetUtcNow();
        var roles = new[] { AppRoles.TenantOwner };
        var (accessToken, accessExpiresAtUtc) = _jwtTokenService.CreateAccessToken(owner, roles, utcNow);
        var (rawRefresh, refreshHash, refreshExpiresAtUtc) = _jwtTokenService.CreateRefreshToken(utcNow);

        _dbContext.RefreshTokens.Add(new UserRefreshToken(
            owner.Id,
            tenant.Id,
            Guid.NewGuid(),
            refreshHash,
            refreshExpiresAtUtc));

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Onboarded tenant {TenantId} ({TenantSlug}) with initial branch {BranchId}",
            tenant.Id,
            tenant.Slug,
            branch.Id);

        var profile = new CurrentUserDto(
            owner.Id,
            owner.Email,
            owner.FullName,
            tenant.Id,
            tenant.Name,
            roles,
            []);

        return new AuthResponseDto(
            accessToken,
            accessExpiresAtUtc,
            rawRefresh,
            refreshExpiresAtUtc,
            profile);
    }
}

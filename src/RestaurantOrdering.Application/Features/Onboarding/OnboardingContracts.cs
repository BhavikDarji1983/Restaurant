using RestaurantOrdering.Application.Features.Auth;

namespace RestaurantOrdering.Application.Features.Onboarding;

public sealed record RegisterTenantRequest(
    string TenantName,
    string TenantSlug,
    string RestaurantName,
    string BranchName,
    string BranchCode,
    string TimeZoneId,
    string CurrencyCode,
    string OwnerFullName,
    string OwnerEmail,
    string OwnerPassword);

public interface IOnboardingService
{
    Task<AuthResponseDto> RegisterTenantAsync(
        RegisterTenantRequest request,
        CancellationToken cancellationToken);
}

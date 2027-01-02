using FluentValidation;

namespace RestaurantOrdering.Application.Features.PublicSessions;

public sealed record ResolveQrRequest(string Token, string? ExistingSessionToken = null);

public sealed record QrResolveResponseDto(
    string SessionToken,
    DateTimeOffset SessionExpiresAtUtc,
    string RestaurantName,
    string BranchName,
    string TableNumber,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    string? BrandDisplayName = null,
    string? LogoUrl = null,
    string? PrimaryColorHex = null,
    string QrDisplayMode = "DigitalMenu");

public sealed record GuestSessionInfoDto(
    Guid SessionId,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset LastActivityAtUtc,
    string RestaurantName,
    string BranchName,
    string TableNumber,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    string? BrandDisplayName = null,
    string? LogoUrl = null,
    string? PrimaryColorHex = null,
    string QrDisplayMode = "DigitalMenu");

public sealed class ResolveQrRequestValidator : AbstractValidator<ResolveQrRequest>
{
    public ResolveQrRequestValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty()
            .MinimumLength(16)
            .MaximumLength(512);

        RuleFor(x => x.ExistingSessionToken)
            .MaximumLength(512)
            .When(x => !string.IsNullOrEmpty(x.ExistingSessionToken));
    }
}

public interface IPublicQrSessionService
{
    Task<QrResolveResponseDto> ResolveQrAsync(ResolveQrRequest request, CancellationToken cancellationToken);
    Task<GuestSessionInfoDto> GetCurrentSessionAsync(string rawSessionToken, CancellationToken cancellationToken);
    Task CloseSessionAsync(string rawSessionToken, CancellationToken cancellationToken);
}

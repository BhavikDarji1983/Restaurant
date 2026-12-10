namespace RestaurantOrdering.Application.Features.PublicOrdering;

public sealed record CartLineRequest(
    Guid MenuItemId,
    Guid? VariantId,
    IReadOnlyList<Guid> ModifierIds,
    int Quantity,
    string? SpecialInstructions = null);

public sealed record ValidateCartRequest(IReadOnlyList<CartLineRequest> Items);

public sealed record ValidatedCartModifierDto(
    Guid ModifierId,
    string Name,
    decimal PriceDelta);

public sealed record ValidatedCartLineDto(
    int LineIndex,
    Guid MenuItemId,
    string ItemName,
    Guid? VariantId,
    string? VariantName,
    decimal UnitBasePrice,
    decimal ModifiersUnitDelta,
    decimal UnitEffectivePrice,
    int Quantity,
    decimal LineTotal,
    bool IsAvailable,
    string? UnavailableReason,
    string? SpecialInstructions,
    IReadOnlyList<ValidatedCartModifierDto> Modifiers);

public sealed record ValidatedCartIssueDto(
    int LineIndex,
    Guid MenuItemId,
    string Code,
    string Message);

public sealed record ValidatedCartResponseDto(
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    decimal Subtotal,
    decimal ServiceChargeAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    bool IsValid,
    IReadOnlyList<ValidatedCartLineDto> Lines,
    IReadOnlyList<ValidatedCartIssueDto> Issues);

public interface ICartValidationService
{
    Task<ValidatedCartResponseDto> ValidateCartAsync(
        string rawSessionToken,
        ValidateCartRequest request,
        CancellationToken cancellationToken);
}

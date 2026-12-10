using FluentValidation;

namespace RestaurantOrdering.Application.Features.Restaurants;

public sealed class CreateRestaurantRequestValidator : AbstractValidator<CreateRestaurantRequest>
{
    public CreateRestaurantRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug)
            .NotEmpty()
            .MaximumLength(120)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$");
    }
}

public sealed class UpdateRestaurantSettingsRequestValidator : AbstractValidator<UpdateRestaurantSettingsRequest>
{
    public UpdateRestaurantSettingsRequestValidator()
    {
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3).Matches("^[A-Za-z]{3}$");
        RuleFor(x => x.TaxRatePercent).InclusiveBetween(0m, 100m);
        RuleFor(x => x.ServiceChargePercent).InclusiveBetween(0m, 100m);
        RuleFor(x => x.QrSessionExpiryMinutes).InclusiveBetween(15, 1440);
    }
}

public sealed class CreateBranchRequestValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.TimeZoneId).NotEmpty().MaximumLength(100);
    }
}

public sealed class UpdateBranchRequestValidator : AbstractValidator<UpdateBranchRequest>
{
    public UpdateBranchRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.TimeZoneId).NotEmpty().MaximumLength(100);
    }
}

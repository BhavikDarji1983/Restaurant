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

public sealed class UpdateBranchHoursRequestValidator : AbstractValidator<UpdateBranchHoursRequest>
{
    public UpdateBranchHoursRequestValidator()
    {
        RuleFor(x => x.Days)
            .NotNull()
            .Must(days => days.Count == 7 && days.Select(d => d.Day).Distinct().Count() == 7)
            .WithMessage("All 7 days of the week must be provided exactly once.");

        RuleForEach(x => x.Days).ChildRules(day =>
        {
            day.RuleFor(d => d.OpenTime)
                .Must(t => TimeOnly.TryParseExact(t, "HH:mm", out _))
                .When(d => !d.IsClosed)
                .WithMessage("OpenTime must be in HH:mm format.");
            day.RuleFor(d => d.CloseTime)
                .Must(t => TimeOnly.TryParseExact(t, "HH:mm", out _))
                .When(d => !d.IsClosed)
                .WithMessage("CloseTime must be in HH:mm format.");
            day.RuleFor(d => d)
                .Must(d =>
                {
                    if (d.IsClosed) return true;
                    if (!TimeOnly.TryParseExact(d.OpenTime, "HH:mm", out var open) ||
                        !TimeOnly.TryParseExact(d.CloseTime, "HH:mm", out var close))
                    {
                        return true;
                    }
                    return close > open;
                })
                .WithMessage("CloseTime must be later than OpenTime when the branch is open.");
        });
    }
}

public sealed class UpdateTenantBrandingRequestValidator : AbstractValidator<UpdateTenantBrandingRequest>
{
    public UpdateTenantBrandingRequestValidator()
    {
        RuleFor(x => x.BrandDisplayName).MaximumLength(150);
        RuleFor(x => x.PrimaryColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.PrimaryColorHex))
            .WithMessage("Primary color must be a valid 6-digit hex color like #B45309.");
        RuleFor(x => x.SupportEmail)
            .EmailAddress()
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.SupportEmail));
        RuleFor(x => x.SupportPhone).MaximumLength(40);
    }
}

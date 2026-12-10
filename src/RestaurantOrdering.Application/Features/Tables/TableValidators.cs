using FluentValidation;

namespace RestaurantOrdering.Application.Features.Tables;

public sealed class CreateDiningAreaRequestValidator : AbstractValidator<CreateDiningAreaRequest>
{
    public CreateDiningAreaRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}

public sealed class UpdateDiningAreaRequestValidator : AbstractValidator<UpdateDiningAreaRequest>
{
    public UpdateDiningAreaRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}

public sealed class CreateTableRequestValidator : AbstractValidator<CreateTableRequest>
{
    public CreateTableRequestValidator()
    {
        RuleFor(x => x.TableNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 50);
    }
}

public sealed class UpdateTableRequestValidator : AbstractValidator<UpdateTableRequest>
{
    public UpdateTableRequestValidator()
    {
        RuleFor(x => x.TableNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 50);
    }
}

public sealed class GenerateQrTokenRequestValidator : AbstractValidator<GenerateQrTokenRequest>
{
    public GenerateQrTokenRequestValidator()
    {
        RuleFor(x => x.ExpiresInDays)
            .InclusiveBetween(1, 3650)
            .When(x => x.ExpiresInDays.HasValue);
    }
}

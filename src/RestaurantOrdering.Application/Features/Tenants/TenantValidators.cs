using FluentValidation;
using RestaurantOrdering.Domain.Identity;

namespace RestaurantOrdering.Application.Features.Tenants;

public sealed class CreateStaffUserRequestValidator : AbstractValidator<CreateStaffUserRequest>
{
    public CreateStaffUserRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);

        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(role => AppRoles.TenantAssignable.Contains(role, StringComparer.Ordinal))
            .WithMessage($"Role must be one of: {string.Join(", ", AppRoles.TenantAssignable)}.");

        RuleFor(x => x.BranchIds)
            .NotNull()
            .Must(ids => ids.Count > 0)
            .When(x => AppRoles.IsBranchScoped(x.Role))
            .WithMessage("At least one branch assignment is required for branch-scoped roles.");

        RuleForEach(x => x.BranchIds)
            .NotEmpty()
            .When(x => x.BranchIds is not null);
    }
}

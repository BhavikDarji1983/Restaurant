using FluentValidation;

namespace RestaurantOrdering.Application.Features.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MaximumLength(200);
    }
}

public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty()
            .MinimumLength(20)
            .MaximumLength(512);
    }
}

public sealed class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty()
            .When(x => !x.RevokeAllSessions)
            .WithMessage("RefreshToken is required unless RevokeAllSessions is true.");

        RuleFor(x => x.RefreshToken)
            .MaximumLength(512)
            .When(x => !string.IsNullOrEmpty(x.RefreshToken));
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty()
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Display name is required.")
            .MaximumLength(150);

        RuleFor(x => x.FullName)
            .Must(name => name.Trim().Length >= 2)
            .WithMessage("Display name must be at least 2 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.FullName));

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(40)
            .When(x => !string.IsNullOrEmpty(x.PhoneNumber));
    }
}

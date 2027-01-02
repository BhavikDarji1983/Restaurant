using FluentValidation;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Application.Features.Menu;

public sealed class SaveMenuBrochureRequestValidator : AbstractValidator<SaveMenuBrochureRequest>
{
    private static readonly string[] AllowedThemes = ["classic", "bistro", "minimal", "dark"];
    private static readonly string[] AllowedLayouts = ["single-column", "two-column", "cards"];

    public SaveMenuBrochureRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(160);

        RuleFor(x => x.Subtitle).MaximumLength(300);
        RuleFor(x => x.FooterText).MaximumLength(500);

        RuleFor(x => x.ThemeKey)
            .NotEmpty()
            .Must(v => AllowedThemes.Contains(v.Trim().ToLowerInvariant(), StringComparer.Ordinal))
            .WithMessage($"ThemeKey must be one of: {string.Join(", ", AllowedThemes)}.");

        RuleFor(x => x.LayoutStyle)
            .NotEmpty()
            .Must(v => AllowedLayouts.Contains(v.Trim().ToLowerInvariant(), StringComparer.Ordinal))
            .WithMessage($"LayoutStyle must be one of: {string.Join(", ", AllowedLayouts)}.");

        RuleFor(x => x.PrimaryColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.PrimaryColorHex))
            .WithMessage("PrimaryColorHex must be a 6-digit hex color like #B45309.");

        RuleFor(x => x.AccentColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.AccentColorHex))
            .WithMessage("AccentColorHex must be a 6-digit hex color like #1E40AF.");

        RuleFor(x => x.Sections)
            .NotNull()
            .Must(s => s.Count <= 40)
            .WithMessage("A brochure cannot contain more than 40 sections.");

        RuleForEach(x => x.Sections).ChildRules(section =>
        {
            section.RuleFor(s => s.Title).NotEmpty().MaximumLength(120);
            section.RuleFor(s => s.Subtitle).MaximumLength(300);
            section.RuleFor(s => s.Items)
                .NotNull()
                .Must(items => items.Count <= 100)
                .WithMessage("A brochure section cannot contain more than 100 items.");
        });
    }
}

public sealed class UpdateQrDisplayModeRequestValidator : AbstractValidator<UpdateQrDisplayModeRequest>
{
    public UpdateQrDisplayModeRequestValidator()
    {
        RuleFor(x => x.QrDisplayMode)
            .NotEmpty()
            .Must(v => Enum.TryParse<QrDisplayMode>(v.Trim(), ignoreCase: true, out _))
            .WithMessage("QrDisplayMode must be 'DigitalMenu' or 'Brochure'.");
    }
}

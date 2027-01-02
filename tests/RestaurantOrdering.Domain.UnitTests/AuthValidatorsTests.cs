using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class AuthValidatorsTests
{
    [Fact]
    public void LoginRequestValidator_RejectsInvalidEmailAndEmptyPassword()
    {
        var validator = new LoginRequestValidator();
        var result = validator.Validate(new LoginRequest("not-an-email", ""));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(LoginRequest.Email));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(LoginRequest.Password));
    }

    [Fact]
    public void LogoutRequestValidator_RequiresRefreshTokenWhenNotRevokingAll()
    {
        var validator = new LogoutRequestValidator();

        var invalid = validator.Validate(new LogoutRequest(null, RevokeAllSessions: false));
        var valid = validator.Validate(new LogoutRequest(null, RevokeAllSessions: true));

        Assert.False(invalid.IsValid);
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void CreateStaffUserRequestValidator_RejectsPlatformAdminAndRequiresBranchForStaff()
    {
        var validator = new CreateStaffUserRequestValidator();

        var platformAdminAttempt = validator.Validate(new CreateStaffUserRequest(
            "admin@bistro.local",
            "Bad Role",
            "StrongPass123",
            AppRoles.PlatformAdmin,
            []));

        var branchStaffWithoutBranches = validator.Validate(new CreateStaffUserRequest(
            "staff@bistro.local",
            "No Branch Staff",
            "StrongPass123",
            AppRoles.Staff,
            []));

        var validManager = validator.Validate(new CreateStaffUserRequest(
            "manager@bistro.local",
            "Valid Manager",
            "StrongPass123",
            AppRoles.BranchManager,
            [Guid.NewGuid()]));

        Assert.False(platformAdminAttempt.IsValid);
        Assert.False(branchStaffWithoutBranches.IsValid);
        Assert.True(validManager.IsValid);
    }

    [Fact]
    public void UpdateProfileRequestValidator_ValidatesFullNameAndPhone()
    {
        var validator = new UpdateProfileRequestValidator();

        Assert.False(validator.Validate(new UpdateProfileRequest(" ")).IsValid);
        Assert.False(validator.Validate(new UpdateProfileRequest("A")).IsValid);
        Assert.True(validator.Validate(new UpdateProfileRequest("Bhavik Darji", "+91-9876543210")).IsValid);
        Assert.True(validator.Validate(new UpdateProfileRequest("Bhavik Darji", null)).IsValid);
    }
}

namespace RestaurantOrdering.Application.Features.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record LogoutRequest(string? RefreshToken, bool RevokeAllSessions = false);

public sealed record AssignedBranchDto(
    Guid BranchId,
    Guid RestaurantId,
    string Name,
    string Code);

public sealed record CurrentUserDto(
    Guid UserId,
    string Email,
    string FullName,
    Guid? TenantId,
    string? TenantName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<AssignedBranchDto> AssignedBranches,
    string? PhoneNumber = null);

public sealed record UpdateProfileRequest(
    string FullName,
    string? PhoneNumber = null);

public sealed record AuthResponseDto(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    CurrentUserDto User);

namespace RestaurantOrdering.Application.Common.Security;

public static class AuthPolicies
{
    public const string TenantMember = nameof(TenantMember);
    public const string TenantOwnerOnly = nameof(TenantOwnerOnly);
    public const string BranchManagerOrOwner = nameof(BranchManagerOrOwner);
    public const string StaffOrAbove = nameof(StaffOrAbove);
}

public static class AppClaimTypes
{
    public const string TenantId = "tenant_id";
}

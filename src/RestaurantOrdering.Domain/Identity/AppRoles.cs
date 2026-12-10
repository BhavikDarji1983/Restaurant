namespace RestaurantOrdering.Domain.Identity;

public static class AppRoles
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string TenantOwner = "TenantOwner";
    public const string BranchManager = "BranchManager";
    public const string Staff = "Staff";
    public const string KitchenStaff = "KitchenStaff";

    public static readonly IReadOnlyList<string> All =
    [
        PlatformAdmin,
        TenantOwner,
        BranchManager,
        Staff,
        KitchenStaff
    ];

    public static readonly IReadOnlyList<string> TenantAssignable =
    [
        TenantOwner,
        BranchManager,
        Staff,
        KitchenStaff
    ];

    public static bool IsBranchScoped(string role) =>
        role is BranchManager or Staff or KitchenStaff;
}

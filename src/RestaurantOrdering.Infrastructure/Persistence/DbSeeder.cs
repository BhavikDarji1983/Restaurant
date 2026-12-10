using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Identity;

namespace RestaurantOrdering.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        bool isDevelopment,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new ApplicationRole(roleName));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Failed creating role {roleName}.");
                }
            }
        }

        var enableDevSeed = isDevelopment && configuration.GetValue<bool>("Seed:EnableDevSeed");
        var devPassword = configuration["Seed:DevUserPassword"];

        if (!enableDevSeed || string.IsNullOrWhiteSpace(devPassword))
        {
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Slug == "demo-bistro", cancellationToken);
        if (tenant is null)
        {
            tenant = new Tenant("Demo Bistro Group", "demo-bistro");
            dbContext.Tenants.Add(tenant);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var restaurant = await dbContext.Restaurants
            .FirstOrDefaultAsync(r => r.TenantId == tenant.Id && r.Slug == "demo-bistro-main", cancellationToken);
        if (restaurant is null)
        {
            restaurant = new Restaurant(tenant.Id, "Demo Bistro", "demo-bistro-main");
            dbContext.Restaurants.Add(restaurant);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (!await dbContext.RestaurantSettings.AnyAsync(s => s.RestaurantId == restaurant.Id, cancellationToken))
        {
            dbContext.RestaurantSettings.Add(new RestaurantSettings(tenant.Id, restaurant.Id));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var mainBranch = await EnsureBranchAsync(
            dbContext,
            tenant.Id,
            restaurant.Id,
            "Main Dining Room",
            "MAIN",
            cancellationToken);

        var patioBranch = await EnsureBranchAsync(
            dbContext,
            tenant.Id,
            restaurant.Id,
            "Garden Patio",
            "PATIO",
            cancellationToken);

        await EnsureSeedUserAsync(
            userManager,
            dbContext,
            "owner@demobistro.local",
            "Demo Owner",
            devPassword,
            tenant.Id,
            AppRoles.TenantOwner,
            [],
            cancellationToken);

        await EnsureSeedUserAsync(
            userManager,
            dbContext,
            "manager@demobistro.local",
            "Main Branch Manager",
            devPassword,
            tenant.Id,
            AppRoles.BranchManager,
            [mainBranch.Id],
            cancellationToken);

        await EnsureSeedUserAsync(
            userManager,
            dbContext,
            "staff@demobistro.local",
            "Patio Staff",
            devPassword,
            tenant.Id,
            AppRoles.Staff,
            [patioBranch.Id],
            cancellationToken);

        await EnsureSeedUserAsync(
            userManager,
            dbContext,
            "kitchen@demobistro.local",
            "Main Kitchen",
            devPassword,
            tenant.Id,
            AppRoles.KitchenStaff,
            [mainBranch.Id],
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Development seed data verified for tenant {TenantSlug}", tenant.Slug);
    }

    private static async Task<RestaurantBranch> EnsureBranchAsync(
        AppDbContext dbContext,
        Guid tenantId,
        Guid restaurantId,
        string name,
        string code,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.RestaurantBranches
            .FirstOrDefaultAsync(b => b.RestaurantId == restaurantId && b.Code == code, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var branch = new RestaurantBranch(tenantId, restaurantId, name, code);
        dbContext.RestaurantBranches.Add(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
        return branch;
    }

    private static async Task EnsureSeedUserAsync(
        UserManager<ApplicationUser> userManager,
        AppDbContext dbContext,
        string email,
        string fullName,
        string password,
        Guid tenantId,
        string role,
        IReadOnlyCollection<Guid> branchIds,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                TenantId = tenantId,
                IsActive = true
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Failed seeding dev user {email}.");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        foreach (var branchId in branchIds)
        {
            var exists = await dbContext.BranchUserAssignments
                .AnyAsync(a => a.UserId == user.Id && a.RestaurantBranchId == branchId, cancellationToken);

            if (!exists)
            {
                dbContext.BranchUserAssignments.Add(new BranchUserAssignment(tenantId, branchId, user.Id));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

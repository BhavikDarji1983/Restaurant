using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Identity;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class AuthAndTenantIsolationTests : IClassFixture<ApiWebApplicationFactory>, IAsyncLifetime
{
    private readonly ApiWebApplicationFactory _factory;
    private readonly string _runSuffix = Guid.NewGuid().ToString("N")[..8];

    private Guid _tenantAId;
    private Guid _tenantBId;
    private Guid _branchA1Id;
    private Guid _branchA2Id;
    private Guid _branchB1Id;
    private Guid _managerAId;

    private string OwnerAEmail => $"owner-a-{_runSuffix}@test.local";
    private string ManagerAEmail => $"manager-a-{_runSuffix}@test.local";
    private string StaffAEmail => $"staff-a-{_runSuffix}@test.local";
    private string OwnerBEmail => $"owner-b-{_runSuffix}@test.local";
    private const string TestPassword = "TestUserPass123";

    public AuthAndTenantIsolationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new ApplicationRole(roleName));
            }
        }

        var tenantA = new Tenant($"Tenant A {_runSuffix}", $"tenant-a-{_runSuffix}");
        var tenantB = new Tenant($"Tenant B {_runSuffix}", $"tenant-b-{_runSuffix}");
        db.Tenants.AddRange(tenantA, tenantB);
        await db.SaveChangesAsync();
        _tenantAId = tenantA.Id;
        _tenantBId = tenantB.Id;

        var restA = new Restaurant(tenantA.Id, "Bistro A", $"bistro-a-{_runSuffix}");
        var restB = new Restaurant(tenantB.Id, "Bistro B", $"bistro-b-{_runSuffix}");
        db.Restaurants.AddRange(restA, restB);
        await db.SaveChangesAsync();

        var branchA1 = new RestaurantBranch(tenantA.Id, restA.Id, "Branch A1", "A1");
        var branchA2 = new RestaurantBranch(tenantA.Id, restA.Id, "Branch A2", "A2");
        var branchB1 = new RestaurantBranch(tenantB.Id, restB.Id, "Branch B1", "B1");
        db.RestaurantBranches.AddRange(branchA1, branchA2, branchB1);
        await db.SaveChangesAsync();
        _branchA1Id = branchA1.Id;
        _branchA2Id = branchA2.Id;
        _branchB1Id = branchB1.Id;

        await CreateUserAsync(userManager, db, OwnerAEmail, "Owner A", tenantA.Id, AppRoles.TenantOwner, []);
        var managerA = await CreateUserAsync(
            userManager,
            db,
            ManagerAEmail,
            "Manager A",
            tenantA.Id,
            AppRoles.BranchManager,
            [_branchA1Id]);
        _managerAId = managerA.Id;

        await CreateUserAsync(
            userManager,
            db,
            StaffAEmail,
            "Staff A",
            tenantA.Id,
            AppRoles.Staff,
            [_branchA1Id]);
        await CreateUserAsync(userManager, db, OwnerBEmail, "Owner B", tenantB.Id, AppRoles.TenantOwner, []);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_RefreshRotation_ReuseDetection_And_Logout_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        using var client = _factory.CreateClient();

        // Invalid password returns 401 with actionable message
        using var badLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(OwnerAEmail, "WrongPassword999"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);
        var badLoginBody = await badLogin.Content.ReadAsStringAsync();
        Assert.Contains("Invalid credentials.", badLoginBody);

        // Valid login succeeds
        var loginAuth = await LoginAsync(client, OwnerAEmail, TestPassword);
        Assert.Equal(_tenantAId, loginAuth.User.TenantId);
        Assert.Contains(AppRoles.TenantOwner, loginAuth.User.Roles);

        // /me requires bearer token
        using var unauthMe = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMe.StatusCode);

        // /me succeeds with access token
        using var meReq = CreateAuthorizedRequest(HttpMethod.Get, "/api/v1/auth/me", loginAuth.AccessToken);
        using var meResp = await client.SendAsync(meReq);
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
        var meDto = await meResp.Content.ReadFromJsonAsync<CurrentUserDto>();
        Assert.NotNull(meDto);
        Assert.Equal(OwnerAEmail, meDto.Email);

        // PUT /me requires bearer token and rejects invalid name
        using var unauthUpdate = await client.PutAsJsonAsync(
            "/api/v1/auth/me",
            new UpdateProfileRequest("Updated Owner"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthUpdate.StatusCode);

        using var badUpdateReq = CreateAuthorizedRequest(HttpMethod.Put, "/api/v1/auth/me", loginAuth.AccessToken);
        badUpdateReq.Content = JsonContent.Create(new UpdateProfileRequest(" "));
        using var badUpdateResp = await client.SendAsync(badUpdateReq);
        Assert.Equal(HttpStatusCode.BadRequest, badUpdateResp.StatusCode);

        // PUT /me updates profile and persists on subsequent GET /me
        using var updateReq = CreateAuthorizedRequest(HttpMethod.Put, "/api/v1/auth/me", loginAuth.AccessToken);
        updateReq.Content = JsonContent.Create(new UpdateProfileRequest("Owner A Updated", "+91-9999900000"));
        using var updateResp = await client.SendAsync(updateReq);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updatedProfile = await updateResp.Content.ReadFromJsonAsync<CurrentUserDto>();
        Assert.NotNull(updatedProfile);
        Assert.Equal("Owner A Updated", updatedProfile.FullName);
        Assert.Equal("+91-9999900000", updatedProfile.PhoneNumber);

        using var meAfterReq = CreateAuthorizedRequest(HttpMethod.Get, "/api/v1/auth/me", loginAuth.AccessToken);
        using var meAfterResp = await client.SendAsync(meAfterReq);
        var meAfterDto = await meAfterResp.Content.ReadFromJsonAsync<CurrentUserDto>();
        Assert.NotNull(meAfterDto);
        Assert.Equal("Owner A Updated", meAfterDto.FullName);
        Assert.Equal("+91-9999900000", meAfterDto.PhoneNumber);

        // Refresh rotates token cleanly
        using var refreshResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(loginAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var rotatedAuth = await refreshResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(rotatedAuth);
        Assert.NotEqual(loginAuth.RefreshToken, rotatedAuth.RefreshToken);

        // Reusing old rotated refresh token fails AND revokes family
        using var reuseResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(loginAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResp.StatusCode);

        // Newly issued family token is now also revoked due to reuse detection
        using var invalidatedRotatedResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(rotatedAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, invalidatedRotatedResp.StatusCode);

        // Fresh login + explicit logout revokes session
        var secondLogin = await LoginAsync(client, OwnerAEmail, TestPassword);
        using var logoutReq = CreateAuthorizedRequest(
            HttpMethod.Post,
            "/api/v1/auth/logout",
            secondLogin.AccessToken,
            new LogoutRequest(secondLogin.RefreshToken));
        using var logoutResp = await client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        using var afterLogoutRefresh = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(secondLogin.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutRefresh.StatusCode);
    }

    [Fact]
    public async Task CrossTenant_And_CrossBranch_Isolation_IsEnforcedServerSide()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        using var client = _factory.CreateClient();
        var ownerAAuth = await LoginAsync(client, OwnerAEmail, TestPassword);
        var managerAAuth = await LoginAsync(client, ManagerAEmail, TestPassword);
        var staffAAuth = await LoginAsync(client, StaffAEmail, TestPassword);

        // Owner A cannot read Tenant B branches or staff
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantBId}/branches",
            ownerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantBId}/branches/{_branchB1Id}/staff",
            ownerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // Owner A cannot create staff in Tenant B or assign a Tenant B branch inside Tenant A
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{_tenantAId}/staff",
            ownerAAuth.AccessToken,
            new CreateStaffUserRequest(
                $"cross-{_runSuffix}@test.local",
                "Cross Tenant",
                TestPassword,
                AppRoles.Staff,
                [_branchB1Id])))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // Manager A sees ONLY assigned Branch A1
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantAId}/branches",
            managerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var branches = await resp.Content.ReadFromJsonAsync<List<BranchSummaryDto>>();
            Assert.NotNull(branches);
            Assert.Single(branches);
            Assert.Equal(_branchA1Id, branches[0].Id);
        }

        // Manager A can read Branch A1 staff, but is denied on unassigned Branch A2
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantAId}/branches/{_branchA1Id}/staff",
            managerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }

        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantAId}/branches/{_branchA2Id}/staff",
            managerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // Staff A is denied manager-level staff listing on Branch A1
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantAId}/branches/{_branchA1Id}/staff",
            staffAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // Owner A revokes Manager A's assignment on Branch A1 -> immediate 403 on Branch A1
        using (var req = CreateAuthorizedRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{_tenantAId}/branches/{_branchA1Id}/assignments/{_managerAId}",
            ownerAAuth.AccessToken,
            new UpdateBranchAssignmentRequest(false)))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        }

        using (var req = CreateAuthorizedRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{_tenantAId}/branches/{_branchA1Id}/staff",
            managerAAuth.AccessToken))
        using (var resp = await client.SendAsync(req))
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }
    }

    private static async Task<AuthResponseDto> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private static HttpRequestMessage CreateAuthorizedRequest(
        HttpMethod method,
        string uri,
        string accessToken,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        string email,
        string fullName,
        Guid tenantId,
        string role,
        IReadOnlyCollection<Guid> branchIds)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            TenantId = tenantId,
            IsActive = true
        };

        var createResult = await userManager.CreateAsync(user, TestPassword);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(user, role);

        foreach (var branchId in branchIds)
        {
            db.BranchUserAssignments.Add(new BranchUserAssignment(tenantId, branchId, user.Id));
        }

        await db.SaveChangesAsync();
        return user;
    }
}

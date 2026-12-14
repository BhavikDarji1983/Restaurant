using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Reporting;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class ReportsAndSettingsTests : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiWebApplicationFactory _factory;

    public ReportsAndSettingsTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Settings_Branding_OperatingHours_Reports_CsvExport_And_Scope_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard Tenant A & Tenant B
        var regA = await PostOnboardingAsync(client, $"rep-a-{suffix}", $"rep-a-{suffix}@test.local");
        var regB = await PostOnboardingAsync(client, $"rep-b-{suffix}", $"rep-b-{suffix}@test.local");
        var tenantAId = regA.User.TenantId!.Value;

        var branchesA = await (await client.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantAId}/branches", regA.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchSummaryDto>>(JsonOptions);
        var branch1 = branchesA![0];

        // Create second branch & staff/manager users
        var branch2 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branch1.RestaurantId}/branches",
            regA.AccessToken,
            new CreateBranchRequest("Branch Two", "BR2", "Asia/Kolkata"))))
            .Content.ReadFromJsonAsync<BranchSummaryDto>(JsonOptions);

        await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/staff",
            regA.AccessToken,
            new CreateStaffUserRequest(
                $"mgr1-{suffix}@test.local",
                "Manager One",
                "MgrPass123",
                AppRoles.BranchManager,
                [branch1.Id])));

        await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/staff",
            regA.AccessToken,
            new CreateStaffUserRequest(
                $"staff1-{suffix}@test.local",
                "Staff One",
                "StaffPass123",
                AppRoles.Staff,
                [branch1.Id])));

        var mgrAuth = await LoginAsync(client, $"mgr1-{suffix}@test.local", "MgrPass123");
        var staffAuth = await LoginAsync(client, $"staff1-{suffix}@test.local", "StaffPass123");

        // 2. Update Tenant Branding (Owner succeeds, Manager forbidden) & Restaurant Tax/Service Settings & Branch Hours
        using (var forbiddenBrandResp = await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantAId}/branding",
            mgrAuth.AccessToken,
            new UpdateTenantBrandingRequest("Fail Name", "#111111", null, null))))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenBrandResp.StatusCode);
        }

        using (var brandResp = await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantAId}/branding",
            regA.AccessToken,
            new UpdateTenantBrandingRequest("Saffron Kitchen Co", "#1e40af", "care@saffron.test", "+91-9800000000"))))
        {
            Assert.Equal(HttpStatusCode.OK, brandResp.StatusCode);
            var branding = (await brandResp.Content.ReadFromJsonAsync<TenantBrandingDto>(JsonOptions))!;
            Assert.Equal("#1E40AF", branding.PrimaryColorHex);
            Assert.Equal("Saffron Kitchen Co", branding.BrandDisplayName);
        }

        using (var settingsResp = await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branch1.RestaurantId}/settings",
            regA.AccessToken,
            new UpdateRestaurantSettingsRequest("INR", 10.00m, 5.00m, true, 120))))
        {
            Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);
        }

        var hoursPayload = Enum.GetValues<DayOfWeek>()
            .Select(d => new BranchOperatingHoursDto(d, d == DayOfWeek.Monday, "10:00", "23:00"))
            .ToList();
        using (var hoursResp = await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantAId}/branches/{branch1.Id}/hours",
            mgrAuth.AccessToken,
            new UpdateBranchHoursRequest(hoursPayload))))
        {
            Assert.Equal(HttpStatusCode.OK, hoursResp.StatusCode);
            var savedHours = (await hoursResp.Content.ReadFromJsonAsync<List<BranchOperatingHoursDto>>(JsonOptions))!;
            Assert.Equal(7, savedHours.Count);
            Assert.True(savedHours.Single(h => h.Day == DayOfWeek.Monday).IsClosed);
        }

        // 3. Create menu item (200.00 INR) -> orders in Branch 1 and Branch 2 -> collect cash + partial refund in Branch 1
        var cat = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branch1.RestaurantId}/menu/categories",
            regA.AccessToken,
            new CreateMenuCategoryRequest("Bowls"))))
            .Content.ReadFromJsonAsync<MenuCategoryDto>(JsonOptions);

        var dish = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branch1.RestaurantId}/menu/items",
            regA.AccessToken,
            new CreateMenuItemRequest(cat!.Id, "Ramen Bowl", 200.00m))))
            .Content.ReadFromJsonAsync<MenuItemDetailDto>(JsonOptions);

        var orderB1 = await SetupTableAndPlaceOrderAsync(client, tenantAId, branch1.Id, regA.AccessToken, "B1-T1", dish!.Id, $"rep-b1-{suffix}", "Saffron Kitchen Co", "#1E40AF");
        var orderB2 = await SetupTableAndPlaceOrderAsync(client, tenantAId, branch2!.Id, regA.AccessToken, "B2-T1", dish.Id, $"rep-b2-{suffix}");

        // Subtotal 200 + 5% service (10) + 10% tax (20) = 230.00
        Assert.Equal(230.00m, orderB1.TotalAmount);

        var cashPayment = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branch1.Id}/orders/{orderB1.Id}/payments/cash",
            staffAuth.AccessToken,
            new RecordCashPaymentRequest("Counter cash"))))
            .Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);

        using (var refundResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branch1.Id}/payments/{cashPayment!.Id}/refund",
            mgrAuth.AccessToken,
            new RefundPaymentRequest(30.00m, "Goodwill discount", $"rep-rf-{suffix}"))))
        {
            Assert.Equal(HttpStatusCode.OK, refundResp.StatusCode);
        }

        // 4. Reports access checks: Staff forbidden (403); Tenant B forbidden (403); Manager unassigned Branch 2 forbidden (403)
        using (var staffReportResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/summary",
            staffAuth.AccessToken)))
        {
            Assert.Equal(HttpStatusCode.Forbidden, staffReportResp.StatusCode);
        }

        using (var tenantBReportResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/summary",
            regB.AccessToken)))
        {
            Assert.Equal(HttpStatusCode.Forbidden, tenantBReportResp.StatusCode);
        }

        using (var unassignedBranchResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/summary?branchId={branch2.Id}",
            mgrAuth.AccessToken)))
        {
            Assert.Equal(HttpStatusCode.Forbidden, unassignedBranchResp.StatusCode);
        }

        // 5. Manager summary (unfiltered) returns ONLY assigned Branch 1; Owner unfiltered returns BOTH branches
        var mgrSummary = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/summary",
            mgrAuth.AccessToken)))
            .Content.ReadFromJsonAsync<OrderRevenueReportDto>(JsonOptions);
        Assert.Equal(1, mgrSummary!.TotalOrders);
        Assert.Equal(230.00m, mgrSummary.GrossOrderTotal);
        Assert.Equal(230.00m, mgrSummary.CashCollectedTotal);
        Assert.Equal(30.00m, mgrSummary.TotalRefunded);
        Assert.Equal(200.00m, mgrSummary.NetCollectedRevenue);

        var ownerSummary = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/summary",
            regA.AccessToken)))
            .Content.ReadFromJsonAsync<OrderRevenueReportDto>(JsonOptions);
        Assert.Equal(2, ownerSummary!.TotalOrders);
        Assert.Equal(460.00m, ownerSummary.GrossOrderTotal);
        Assert.Equal(230.00m, ownerSummary.OutstandingUnpaidTotal);
        Assert.Equal(200.00m, ownerSummary.NetCollectedRevenue);
        Assert.Equal(2, ownerSummary.BranchBreakdown.Count);

        // 6. Export CSV endpoint returns text/csv attachment with both order numbers and calculated totals
        using var csvResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/reports/orders/export",
            regA.AccessToken));
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        Assert.Equal("text/csv", csvResp.Content.Headers.ContentType?.MediaType);
        var csvText = await csvResp.Content.ReadAsStringAsync();
        Assert.Contains("OrderNumber,PlacedAtUtc,BranchName,TableNumber,Status,PaymentStatus", csvText);
        Assert.Contains(orderB1.OrderNumber, csvText);
        Assert.Contains(orderB2.OrderNumber, csvText);
    }

    private static async Task<OrderDetailDto> SetupTableAndPlaceOrderAsync(
        HttpClient client,
        Guid tenantId,
        Guid branchId,
        string ownerToken,
        string tableNumber,
        Guid menuItemId,
        string idempotencyKey,
        string? expectedBrandName = null,
        string? expectedPrimaryColor = null)
    {
        var table = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branchId}/tables",
            ownerToken,
            new CreateTableRequest(tableNumber, 4))))
            .Content.ReadFromJsonAsync<RestaurantTableDto>(JsonOptions);

        var qr = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branchId}/tables/{table!.Id}/qr-tokens",
            ownerToken,
            new GenerateQrTokenRequest())))
            .Content.ReadFromJsonAsync<GeneratedQrTokenDto>(JsonOptions);

        var guestSession = await (await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(qr!.RawToken)))
            .Content.ReadFromJsonAsync<QrResolveResponseDto>(JsonOptions);

        if (expectedBrandName is not null)
        {
            Assert.Equal(expectedBrandName, guestSession!.BrandDisplayName);
        }

        if (expectedPrimaryColor is not null)
        {
            Assert.Equal(expectedPrimaryColor, guestSession!.PrimaryColorHex);
        }

        using var submitReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/orders");
        submitReq.Headers.Add("X-Guest-Session-Token", guestSession!.SessionToken);
        submitReq.Headers.Add("Idempotency-Key", idempotencyKey);
        submitReq.Content = JsonContent.Create(new SubmitOrderRequest(
            [new CartLineRequest(menuItemId, null, [], 1, null)]));

        using var resp = await client.SendAsync(submitReq);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
    }

    private static async Task<AuthResponseDto> PostOnboardingAsync(HttpClient client, string slug, string email)
    {
        using var resp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Tenant {slug}",
                slug,
                $"Rest {slug}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Owner User",
                email,
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
    }

    private static async Task<AuthResponseDto> LoginAsync(HttpClient client, string email, string password)
    {
        using var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
    }

    private static HttpRequestMessage AuthRequest(
        HttpMethod method,
        string uri,
        string token,
        object? payload = null)
    {
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload is not null)
        {
            req.Content = JsonContent.Create(payload);
        }
        return req;
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class OrderCoreTests : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiWebApplicationFactory _factory;

    public OrderCoreTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task OrderSubmission_Idempotency_Snapshots_Transitions_And_Isolation_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard Tenant A + create kitchen & staff users
        using var regResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Order Tenant {suffix}",
                $"order-{suffix}",
                $"Order Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Owner Order",
                $"order-owner-{suffix}@test.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var ownerAuth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
        var tenantId = ownerAuth.User.TenantId!.Value;

        var branches = await (await client.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches", ownerAuth.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchSummaryDto>>(JsonOptions);
        var branch = branches![0];
        var restaurantId = branch.RestaurantId;

        await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/staff",
            ownerAuth.AccessToken,
            new CreateStaffUserRequest(
                $"kitchen-{suffix}@test.local",
                "Kitchen One",
                "KitchenPass123",
                AppRoles.KitchenStaff,
                [branch.Id])));

        await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/staff",
            ownerAuth.AccessToken,
            new CreateStaffUserRequest(
                $"waiter-{suffix}@test.local",
                "Waiter One",
                "WaiterPass123",
                AppRoles.Staff,
                [branch.Id])));

        var kitchenAuth = await LoginAsync(client, $"kitchen-{suffix}@test.local", "KitchenPass123");
        var waiterAuth = await LoginAsync(client, $"waiter-{suffix}@test.local", "WaiterPass123");

        // 2. Create menu item with daily stock limit 5
        var cat = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/categories",
            ownerAuth.AccessToken,
            new CreateMenuCategoryRequest("Entrees"))))
            .Content.ReadFromJsonAsync<MenuCategoryDto>(JsonOptions);

        var pasta = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            ownerAuth.AccessToken,
            new CreateMenuItemRequest(cat!.Id, "Truffle Pasta", 400.00m))))
            .Content.ReadFromJsonAsync<MenuItemDetailDto>(JsonOptions);

        await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/items/{pasta!.Id}/availability",
            ownerAuth.AccessToken,
            new UpdateBranchMenuItemAvailabilityRequest(true, 5, null, null)));

        // 3. Create 2 tables + 2 separate guest sessions
        var table1 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("T-01", 4))))
            .Content.ReadFromJsonAsync<RestaurantTableDto>(JsonOptions);

        var table2 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("T-02", 4))))
            .Content.ReadFromJsonAsync<RestaurantTableDto>(JsonOptions);

        var qr1 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table1!.Id}/qr-tokens",
            ownerAuth.AccessToken,
            new GenerateQrTokenRequest())))
            .Content.ReadFromJsonAsync<GeneratedQrTokenDto>(JsonOptions);

        var qr2 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table2!.Id}/qr-tokens",
            ownerAuth.AccessToken,
            new GenerateQrTokenRequest())))
            .Content.ReadFromJsonAsync<GeneratedQrTokenDto>(JsonOptions);

        var session1 = await (await client.PostAsJsonAsync("/api/v1/public/qr/resolve", new ResolveQrRequest(qr1!.RawToken)))
            .Content.ReadFromJsonAsync<QrResolveResponseDto>(JsonOptions);
        var session2 = await (await client.PostAsJsonAsync("/api/v1/public/qr/resolve", new ResolveQrRequest(qr2!.RawToken)))
            .Content.ReadFromJsonAsync<QrResolveResponseDto>(JsonOptions);

        // 4. Submit order with Idempotency-Key (qty 2 -> stock becomes 3)
        var idemKey = $"order-key-{suffix}-001";
        var submitPayload = new SubmitOrderRequest(
            [new CartLineRequest(pasta.Id, null, [], 2, "Al dente")],
            "Serve together");

        OrderDetailDto createdOrder;
        using (var req1 = GuestOrderRequest(HttpMethod.Post, "/api/v1/public/orders", session1!.SessionToken, idemKey, submitPayload))
        using (var resp1 = await client.SendAsync(req1))
        {
            Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);
            createdOrder = (await resp1.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
            Assert.Equal(OrderStatus.Pending, createdOrder.Status);
            Assert.Equal(840.00m, createdOrder.TotalAmount); // 800 + 5% (40) tax = 840
            Assert.Equal("Truffle Pasta", Assert.Single(createdOrder.Items).ItemName);
        }

        // Duplicate submission with SAME Idempotency-Key + SAME payload replays existing order & does NOT double-decrement stock
        using (var reqReplay = GuestOrderRequest(HttpMethod.Post, "/api/v1/public/orders", session1.SessionToken, idemKey, submitPayload))
        using (var respReplay = await client.SendAsync(reqReplay))
        {
            Assert.Equal(HttpStatusCode.OK, respReplay.StatusCode);
            var replayed = (await respReplay.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
            Assert.Equal(createdOrder.Id, replayed.Id);
            Assert.Equal(createdOrder.OrderNumber, replayed.OrderNumber);
        }

        // Reusing SAME Idempotency-Key with DIFFERENT payload returns 409 Conflict
        using (var reqConflict = GuestOrderRequest(
            HttpMethod.Post,
            "/api/v1/public/orders",
            session1.SessionToken,
            idemKey,
            new SubmitOrderRequest([new CartLineRequest(pasta.Id, null, [], 1)])))
        using (var respConflict = await client.SendAsync(reqConflict))
        {
            Assert.Equal(HttpStatusCode.Conflict, respConflict.StatusCode);
        }

        // Verify stock was decremented only once (5 - 2 = 3 remaining)
        var availAfter = await (await client.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/availability", ownerAuth.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchMenuItemAvailabilityDto>>(JsonOptions);
        Assert.Equal(3, availAfter!.Single(a => a.MenuItemId == pasta.Id).DailyStockLimit);

        // 5. Mutate menu item name & price AFTER order creation -> order snapshot remains unchanged
        await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{pasta.Id}",
            ownerAuth.AccessToken,
            new UpdateMenuItemRequest(cat.Id, "Renamed Expensive Pasta", 999.00m, null, null, false, false, false, false, null, 0, true)));

        using (var snapshotReq = GuestOrderRequest(HttpMethod.Get, $"/api/v1/public/orders/{createdOrder.Id}", session1.SessionToken))
        using (var snapshotResp = await client.SendAsync(snapshotReq))
        {
            Assert.Equal(HttpStatusCode.OK, snapshotResp.StatusCode);
            var snapshotOrder = (await snapshotResp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
            Assert.Equal("Truffle Pasta", snapshotOrder.Items[0].ItemName);
            Assert.Equal(400.00m, snapshotOrder.Items[0].UnitBasePrice);
        }

        // 6. Session 2 cannot read Session 1's order (scoped isolation)
        using (var crossSessionReq = GuestOrderRequest(HttpMethod.Get, $"/api/v1/public/orders/{createdOrder.Id}", session2!.SessionToken))
        using (var crossSessionResp = await client.SendAsync(crossSessionReq))
        {
            Assert.Equal(HttpStatusCode.NotFound, crossSessionResp.StatusCode);
        }

        // 7. Order transitions across roles:
        // Kitchen cannot confirm Pending order (422)
        using (var badKitchen = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/orders/{createdOrder.Id}/transition",
            kitchenAuth.AccessToken,
            new TransitionOrderStatusRequest(OrderStatus.Confirmed)))
        using (var resp = await client.SendAsync(badKitchen))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        }

        // Staff confirms Pending -> Confirmed
        await TransitionAndAssertAsync(client, tenantId, branch.Id, createdOrder.Id, waiterAuth.AccessToken, OrderStatus.Confirmed);

        // Guest cannot cancel after confirmation (422)
        using (var guestCancel = GuestOrderRequest(
            HttpMethod.Post,
            $"/api/v1/public/orders/{createdOrder.Id}/cancel",
            session1.SessionToken,
            body: new CancelOrderRequest("Changed my mind")))
        using (var resp = await client.SendAsync(guestCancel))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        }

        // Kitchen advances Confirmed -> Preparing -> Ready
        await TransitionAndAssertAsync(client, tenantId, branch.Id, createdOrder.Id, kitchenAuth.AccessToken, OrderStatus.Preparing);
        await TransitionAndAssertAsync(client, tenantId, branch.Id, createdOrder.Id, kitchenAuth.AccessToken, OrderStatus.Ready);

        // Staff advances Ready -> Served -> Completed
        await TransitionAndAssertAsync(client, tenantId, branch.Id, createdOrder.Id, waiterAuth.AccessToken, OrderStatus.Served);
        var completed = await TransitionAndAssertAsync(client, tenantId, branch.Id, createdOrder.Id, waiterAuth.AccessToken, OrderStatus.Completed);

        Assert.Equal(6, completed.StatusHistory.Count); // Pending + Confirmed + Preparing + Ready + Served + Completed

        // 8. Guest cancels a fresh Pending order successfully
        using var pendingOrderResp = await client.SendAsync(GuestOrderRequest(
            HttpMethod.Post,
            "/api/v1/public/orders",
            session1.SessionToken,
            $"order-cancel-{suffix}",
            new SubmitOrderRequest([new CartLineRequest(pasta.Id, null, [], 1)])));
        Assert.Equal(HttpStatusCode.Created, pendingOrderResp.StatusCode);
        var pendingOrder = (await pendingOrderResp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;

        using var cancelResp = await client.SendAsync(GuestOrderRequest(
            HttpMethod.Post,
            $"/api/v1/public/orders/{pendingOrder.Id}/cancel",
            session1.SessionToken,
            body: new CancelOrderRequest("Ordered by mistake")));
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelled = (await cancelResp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
    }

    private static async Task<OrderDetailDto> TransitionAndAssertAsync(
        HttpClient client,
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        string token,
        OrderStatus targetStatus)
    {
        using var req = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branchId}/orders/{orderId}/transition",
            token,
            new TransitionOrderStatusRequest(targetStatus));
        using var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var updated = (await resp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
        Assert.Equal(targetStatus, updated.Status);
        return updated;
    }

    private static async Task<AuthResponseDto> LoginAsync(HttpClient client, string email, string password)
    {
        using var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
    }

    private static HttpRequestMessage AuthRequest(HttpMethod method, string uri, string accessToken, object? body = null)
    {
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }
        return req;
    }

    private static HttpRequestMessage GuestOrderRequest(
        HttpMethod method,
        string uri,
        string sessionToken,
        string? idempotencyKey = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Add("X-Guest-Session-Token", sessionToken);
        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            req.Headers.Add("Idempotency-Key", idempotencyKey);
        }
        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }
        return req;
    }
}

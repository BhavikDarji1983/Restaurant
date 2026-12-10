using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class SignalRAndKitchenTests : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiWebApplicationFactory _factory;

    public SignalRAndKitchenTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SignalR_Authorization_Broadcasts_And_KitchenQueue_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard Tenant A & Tenant B
        var regA = await PostOnboardingAsync(client, $"rt-a-{suffix}", $"rt-a-{suffix}@test.local");
        var regB = await PostOnboardingAsync(client, $"rt-b-{suffix}", $"rt-b-{suffix}@test.local");
        var tenantAId = regA.User.TenantId!.Value;

        var branchesA = await (await client.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantAId}/branches", regA.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchSummaryDto>>(JsonOptions);
        var branchA = branchesA![0];

        // Setup menu item + table + QR + guest session in Tenant A
        var cat = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branchA.RestaurantId}/menu/categories",
            regA.AccessToken,
            new CreateMenuCategoryRequest("Grill"))))
            .Content.ReadFromJsonAsync<MenuCategoryDto>(JsonOptions);

        var burger = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branchA.RestaurantId}/menu/items",
            regA.AccessToken,
            new CreateMenuItemRequest(cat!.Id, "Smash Burger", 250.00m))))
            .Content.ReadFromJsonAsync<MenuItemDetailDto>(JsonOptions);

        var table = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/tables",
            regA.AccessToken,
            new CreateTableRequest("T-09", 4))))
            .Content.ReadFromJsonAsync<RestaurantTableDto>(JsonOptions);

        var qr = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/tables/{table!.Id}/qr-tokens",
            regA.AccessToken,
            new GenerateQrTokenRequest())))
            .Content.ReadFromJsonAsync<GeneratedQrTokenDto>(JsonOptions);

        var guestSession = await (await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(qr!.RawToken)))
            .Content.ReadFromJsonAsync<QrResolveResponseDto>(JsonOptions);

        // 2. Unauthorized SignalR group joins must fail with HubException
        await using var anonConnection = BuildHubConnection(accessToken: null);
        await anonConnection.StartAsync();
        await Assert.ThrowsAsync<HubException>(() =>
            anonConnection.InvokeAsync("JoinBranchGroup", tenantAId, branchA.Id));
        await Assert.ThrowsAsync<HubException>(() =>
            anonConnection.InvokeAsync("JoinGuestSessionGroup", "invalid-session-token"));

        await using var tenantBConnection = BuildHubConnection(regB.AccessToken);
        await tenantBConnection.StartAsync();
        await Assert.ThrowsAsync<HubException>(() =>
            tenantBConnection.InvokeAsync("JoinBranchGroup", tenantAId, branchA.Id));

        // 3. Authorized Tenant A branch connection + Guest session connection join groups
        var branchEvents = new List<(string EventName, OrderRealtimeEventDto Payload)>();
        var guestEvents = new List<(string EventName, OrderRealtimeEventDto Payload)>();
        var branchEventSignal = new SemaphoreSlim(0);
        var guestEventSignal = new SemaphoreSlim(0);

        await using var branchConnection = BuildHubConnection(regA.AccessToken);
        branchConnection.On<OrderRealtimeEventDto>("OrderCreated", evt =>
        {
            lock (branchEvents) branchEvents.Add(("OrderCreated", evt));
            branchEventSignal.Release();
        });
        branchConnection.On<OrderRealtimeEventDto>("OrderStatusChanged", evt =>
        {
            lock (branchEvents) branchEvents.Add(("OrderStatusChanged", evt));
            branchEventSignal.Release();
        });
        await branchConnection.StartAsync();
        await branchConnection.InvokeAsync("JoinBranchGroup", tenantAId, branchA.Id);

        await using var guestConnection = BuildHubConnection(accessToken: null);
        guestConnection.On<OrderRealtimeEventDto>("OrderCreated", evt =>
        {
            lock (guestEvents) guestEvents.Add(("OrderCreated", evt));
            guestEventSignal.Release();
        });
        guestConnection.On<OrderRealtimeEventDto>("OrderStatusChanged", evt =>
        {
            lock (guestEvents) guestEvents.Add(("OrderStatusChanged", evt));
            guestEventSignal.Release();
        });
        await guestConnection.StartAsync();
        await guestConnection.InvokeAsync("JoinGuestSessionGroup", guestSession!.SessionToken);

        // 4. Guest submits order -> SignalR emits OrderCreated to both branch & guest groups
        using var submitReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/orders");
        submitReq.Headers.Add("X-Guest-Session-Token", guestSession.SessionToken);
        submitReq.Headers.Add("Idempotency-Key", $"rt-order-{suffix}");
        submitReq.Content = JsonContent.Create(new SubmitOrderRequest(
            [new CartLineRequest(burger!.Id, null, [], 1, "No pickles")]));
        using var submitResp = await client.SendAsync(submitReq);
        Assert.Equal(HttpStatusCode.Created, submitResp.StatusCode);
        var order = (await submitResp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;

        Assert.True(await branchEventSignal.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await guestEventSignal.WaitAsync(TimeSpan.FromSeconds(5)));

        // 5. Confirm order -> Kitchen queue shows it -> Preparing -> Ready
        using (var confirmResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/{order.Id}/transition",
            regA.AccessToken,
            new TransitionOrderStatusRequest(OrderStatus.Confirmed))))
        {
            Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        }

        Assert.True(await branchEventSignal.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await guestEventSignal.WaitAsync(TimeSpan.FromSeconds(5)));

        using var kdsResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/kitchen-queue",
            regA.AccessToken));
        Assert.Equal(HttpStatusCode.OK, kdsResp.StatusCode);
        var kdsQueue = (await kdsResp.Content.ReadFromJsonAsync<List<OrderDetailDto>>(JsonOptions))!;
        var ticket = Assert.Single(kdsQueue, o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Confirmed, ticket.Status);
        Assert.Equal("No pickles", ticket.Items[0].SpecialInstructions);

        lock (branchEvents)
        {
            Assert.Contains(branchEvents, e => e.EventName == "OrderCreated" && e.Payload.OrderId == order.Id);
            Assert.Contains(branchEvents, e => e.EventName == "OrderStatusChanged" && e.Payload.Status == OrderStatus.Confirmed);
        }

        lock (guestEvents)
        {
            Assert.Contains(guestEvents, e => e.EventName == "OrderCreated" && e.Payload.OrderId == order.Id);
            Assert.Contains(guestEvents, e => e.EventName == "OrderStatusChanged" && e.Payload.Status == OrderStatus.Confirmed);
        }
    }

    private HubConnection BuildHubConnection(string? accessToken)
    {
        return new HubConnectionBuilder()
            .WithUrl($"{_factory.Server.BaseAddress}hubs/orders", options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                if (!string.IsNullOrEmpty(accessToken))
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
                }
            })
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .Build();
    }

    private static async Task<AuthResponseDto> PostOnboardingAsync(
        HttpClient client,
        string slug,
        string email)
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
                "Owner",
                email,
                "OwnerPass123"));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
    }

    private static HttpRequestMessage AuthRequest(
        HttpMethod method,
        string uri,
        string accessToken,
        object? body = null)
    {
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }
        return req;
    }
}

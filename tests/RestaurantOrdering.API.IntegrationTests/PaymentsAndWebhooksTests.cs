using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class PaymentsAndWebhooksTests : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiWebApplicationFactory _factory;

    public PaymentsAndWebhooksTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Cash_RazorpayAdapter_SignedIdempotentWebhook_And_Refunds_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        const string webhookSecret = "whsec_test_secret_123456";
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var mockHandler = new MockRazorpayHttpHandler(suffix);

        using var configuredFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Payments:Razorpay:Enabled", "true");
            builder.UseSetting("Payments:Razorpay:KeyId", "rzp_test_sandbox123");
            builder.UseSetting("Payments:Razorpay:KeySecret", "rzp_secret_sandbox123");
            builder.UseSetting("Payments:Razorpay:WebhookSecret", webhookSecret);
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient("Razorpay")
                    .ConfigurePrimaryHttpMessageHandler(() => mockHandler);
            });
        });

        using var client = configuredFactory.CreateClient();

        // 1. Verify unconfigured Razorpay instance rejects online payment explicitly without faking success.
        using var unconfiguredClient = _factory.CreateClient();
        var regA = await PostOnboardingAsync(client, $"pay-a-{suffix}", $"pay-a-{suffix}@test.local");
        var regB = await PostOnboardingAsync(client, $"pay-b-{suffix}", $"pay-b-{suffix}@test.local");
        var tenantAId = regA.User.TenantId!.Value;

        var branchesA = await (await client.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantAId}/branches", regA.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchSummaryDto>>(JsonOptions);
        var branchA = branchesA![0];

        // Create a Staff user (must NOT be allowed to issue refunds; only Manager/Owner can).
        await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/staff",
            regA.AccessToken,
            new CreateStaffUserRequest(
                $"cashier-{suffix}@test.local",
                "Cashier One",
                "CashierPass123",
                AppRoles.Staff,
                [branchA.Id])));
        var staffAuth = await LoginAsync(client, $"cashier-{suffix}@test.local", "CashierPass123");

        // Setup menu item + table + QR + guest session
        var cat = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branchA.RestaurantId}/menu/categories",
            regA.AccessToken,
            new CreateMenuCategoryRequest("Mains"))))
            .Content.ReadFromJsonAsync<MenuCategoryDto>(JsonOptions);

        var dish = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/restaurants/{branchA.RestaurantId}/menu/items",
            regA.AccessToken,
            new CreateMenuItemRequest(cat!.Id, "Pasta Alfredo", 300.00m))))
            .Content.ReadFromJsonAsync<MenuItemDetailDto>(JsonOptions);

        var table = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/tables",
            regA.AccessToken,
            new CreateTableRequest("T-21", 4))))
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

        // 2. Guest places Order 1 (Cash flow) and Order 2 (Online Razorpay flow).
        var order1 = await PlaceOrderAsync(client, guestSession!.SessionToken, $"pay-ord1-{suffix}", dish!.Id);
        var order2 = await PlaceOrderAsync(client, guestSession.SessionToken, $"pay-ord2-{suffix}", dish.Id);

        // Unconfigured gateway returns 422 instead of fake success.
        using (var unconfiguredOnlineReq = CreateGuestPaymentRequest(
            order1.Id,
            guestSession.SessionToken,
            $"unconf-{suffix}",
            PaymentMethod.OnlineRazorpay))
        using (var unconfiguredOnlineResp = await unconfiguredClient.SendAsync(unconfiguredOnlineReq))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfiguredOnlineResp.StatusCode);
        }

        // 3. Connect SignalR guest listener to verify OrderPaymentUpdated emissions.
        var paymentSignal = new SemaphoreSlim(0);
        var receivedPaymentEvents = new List<OrderRealtimeEventDto>();

        await using var guestHub = new HubConnectionBuilder()
            .WithUrl($"{configuredFactory.Server.BaseAddress}hubs/orders", options =>
            {
                options.HttpMessageHandlerFactory = _ => configuredFactory.Server.CreateHandler();
            })
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .Build();
        guestHub.On<OrderRealtimeEventDto>("OrderPaymentUpdated", evt =>
        {
            lock (receivedPaymentEvents) receivedPaymentEvents.Add(evt);
            paymentSignal.Release();
        });
        await guestHub.StartAsync();
        await guestHub.InvokeAsync("JoinGuestSessionGroup", guestSession.SessionToken);

        // 4. Guest requests Cash payment -> idempotent replay + conflict check -> Staff records Cash captured.
        using (var cashReq1 = CreateGuestPaymentRequest(order1.Id, guestSession.SessionToken, $"cash-key-{suffix}", PaymentMethod.Cash))
        using (var cashResp1 = await client.SendAsync(cashReq1))
        {
            Assert.Equal(HttpStatusCode.Created, cashResp1.StatusCode);
            var cashDto = (await cashResp1.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions))!;
            Assert.Equal(PaymentState.Pending, cashDto.Status);
        }

        // Replay returns 200 OK
        using (var cashReplayReq = CreateGuestPaymentRequest(order1.Id, guestSession.SessionToken, $"cash-key-{suffix}", PaymentMethod.Cash))
        using (var cashReplayResp = await client.SendAsync(cashReplayReq))
        {
            Assert.Equal(HttpStatusCode.OK, cashReplayResp.StatusCode);
        }

        // Mismatched method on same Idempotency-Key returns 409 Conflict
        using (var conflictReq = CreateGuestPaymentRequest(order1.Id, guestSession.SessionToken, $"cash-key-{suffix}", PaymentMethod.OnlineRazorpay))
        using (var conflictResp = await client.SendAsync(conflictReq))
        {
            Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
        }

        // Consume Pending signal
        Assert.True(await paymentSignal.WaitAsync(TimeSpan.FromSeconds(5)));

        // Staff marks cash collected
        using (var collectResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/{order1.Id}/payments/cash",
            staffAuth.AccessToken,
            new RecordCashPaymentRequest("Paid in cash at table"))))
        {
            Assert.Equal(HttpStatusCode.Created, collectResp.StatusCode);
            var capturedCash = (await collectResp.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions))!;
            Assert.Equal(PaymentState.Captured, capturedCash.Status);
        }

        Assert.True(await paymentSignal.WaitAsync(TimeSpan.FromSeconds(5)));

        // 5. Guest initiates Razorpay payment for Order 2 -> verify real gateway HTTP call & no secret leaked.
        PaymentDto onlinePayment;
        using (var onlineReq = CreateGuestPaymentRequest(order2.Id, guestSession.SessionToken, $"rzp-key-{suffix}", PaymentMethod.OnlineRazorpay))
        using (var onlineResp = await client.SendAsync(onlineReq))
        {
            Assert.Equal(HttpStatusCode.Created, onlineResp.StatusCode);
            onlinePayment = (await onlineResp.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions))!;
        }

        Assert.Equal(PaymentState.Pending, onlinePayment.Status);
        Assert.Equal($"order_mock_{suffix}_001", onlinePayment.ProviderOrderId);
        Assert.NotNull(onlinePayment.Checkout);
        Assert.Equal("rzp_test_sandbox123", onlinePayment.Checkout!.KeyId);
        Assert.Equal(Convert.ToInt64(order2.TotalAmount * 100m), onlinePayment.Checkout.AmountSubunits);
        Assert.True(mockHandler.SeenOrderAuthHeader);

        // 6. Webhook with bad signature -> 401 Unauthorized.
        var captureWebhookBody = JsonSerializer.Serialize(new
        {
            @event = "payment.captured",
            payload = new
            {
                payment = new
                {
                    entity = new
                    {
                        id = $"pay_mock_{suffix}",
                        order_id = onlinePayment.ProviderOrderId,
                        amount = Convert.ToInt64(order2.TotalAmount * 100m),
                        currency = "INR"
                    }
                }
            }
        });

        using (var badSigReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/payments/razorpay"))
        {
            badSigReq.Headers.Add("X-Razorpay-Signature", "deadbeef0000");
            badSigReq.Headers.Add("X-Razorpay-Event-Id", $"evt_{suffix}");
            badSigReq.Content = new StringContent(captureWebhookBody, Encoding.UTF8, "application/json");
            using var badSigResp = await client.SendAsync(badSigReq);
            Assert.Equal(HttpStatusCode.Unauthorized, badSigResp.StatusCode);
        }

        // 7. Signed webhook -> 200 OK -> captures payment, marks order Paid, emits SignalR.
        var validSig = ComputeHmacSha256Hex(captureWebhookBody, webhookSecret);
        using (var goodSigReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/payments/razorpay"))
        {
            goodSigReq.Headers.Add("X-Razorpay-Signature", validSig);
            goodSigReq.Headers.Add("X-Razorpay-Event-Id", $"evt_{suffix}");
            goodSigReq.Content = new StringContent(captureWebhookBody, Encoding.UTF8, "application/json");
            using var goodSigResp = await client.SendAsync(goodSigReq);
            Assert.Equal(HttpStatusCode.OK, goodSigResp.StatusCode);
            var ack = (await goodSigResp.Content.ReadFromJsonAsync<WebhookProcessingResult>(JsonOptions))!;
            Assert.True(ack.Accepted);
            Assert.False(ack.AlreadyProcessed);
            Assert.Equal(onlinePayment.Id, ack.PaymentId);
        }

        // Duplicate webhook event delivery is idempotently ignored.
        using (var dupSigReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/payments/razorpay"))
        {
            dupSigReq.Headers.Add("X-Razorpay-Signature", validSig);
            dupSigReq.Headers.Add("X-Razorpay-Event-Id", $"evt_{suffix}");
            dupSigReq.Content = new StringContent(captureWebhookBody, Encoding.UTF8, "application/json");
            using var dupSigResp = await client.SendAsync(dupSigReq);
            Assert.Equal(HttpStatusCode.OK, dupSigResp.StatusCode);
            var dupAck = (await dupSigResp.Content.ReadFromJsonAsync<WebhookProcessingResult>(JsonOptions))!;
            Assert.True(dupAck.Accepted);
            Assert.True(dupAck.AlreadyProcessed);
        }

        // Verify Order 2 now Paid and transaction recorded once.
        var updatedOrder2 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/{order2.Id}",
            regA.AccessToken)))
            .Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions);
        Assert.Equal(OrderPaymentStatus.Paid, updatedOrder2!.PaymentStatus);

        var order2Payments = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/{order2.Id}/payments",
            regA.AccessToken)))
            .Content.ReadFromJsonAsync<List<PaymentDto>>(JsonOptions);
        Assert.Single(order2Payments!);
        Assert.Equal(PaymentState.Captured, order2Payments![0].Status);
        Assert.Equal($"pay_mock_{suffix}", order2Payments[0].ProviderPaymentId);
        Assert.Single(order2Payments[0].Transactions, t => t.ProviderEventId == $"evt_{suffix}");

        // 8. Authorization & Refunds: Staff cannot refund (403); Tenant B cannot access Tenant A payments (403); Owner refunds partially -> 422 over balance -> full.
        using (var staffRefundResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/payments/{onlinePayment.Id}/refund",
            staffAuth.AccessToken,
            new RefundPaymentRequest(50.00m, "Staff attempt", $"rf-staff-{suffix}"))))
        {
            Assert.Equal(HttpStatusCode.Forbidden, staffRefundResp.StatusCode);
        }

        using (var crossTenantResp = await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/payments",
            regB.AccessToken)))
        {
            Assert.Equal(HttpStatusCode.Forbidden, crossTenantResp.StatusCode);
        }

        using (var partialRefundResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/payments/{onlinePayment.Id}/refund",
            regA.AccessToken,
            new RefundPaymentRequest(100.00m, "Partial refund", $"rf-part-{suffix}"))))
        {
            Assert.Equal(HttpStatusCode.OK, partialRefundResp.StatusCode);
            var refundedDto = (await partialRefundResp.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions))!;
            Assert.Equal(PaymentState.PartiallyRefunded, refundedDto.Status);
            Assert.Equal(100.00m, refundedDto.RefundedAmount);
        }

        var remainingBalance = order2.TotalAmount - 100.00m;
        using (var overRefundResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/payments/{onlinePayment.Id}/refund",
            regA.AccessToken,
            new RefundPaymentRequest(remainingBalance + 1.00m, "Too much", $"rf-over-{suffix}"))))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, overRefundResp.StatusCode);
        }

        using (var finalRefundResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/payments/{onlinePayment.Id}/refund",
            regA.AccessToken,
            new RefundPaymentRequest(remainingBalance, "Remainder refund", $"rf-full-{suffix}"))))
        {
            Assert.Equal(HttpStatusCode.OK, finalRefundResp.StatusCode);
            var finalDto = (await finalRefundResp.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions))!;
            Assert.Equal(PaymentState.Refunded, finalDto.Status);
            Assert.Equal(order2.TotalAmount, finalDto.RefundedAmount);
        }

        var refundedOrder2 = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantAId}/branches/{branchA.Id}/orders/{order2.Id}",
            regA.AccessToken)))
            .Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions);
        Assert.Equal(OrderPaymentStatus.Refunded, refundedOrder2!.PaymentStatus);
    }

    private static async Task<OrderDetailDto> PlaceOrderAsync(
        HttpClient client,
        string sessionToken,
        string idempotencyKey,
        Guid menuItemId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/orders");
        req.Headers.Add("X-Guest-Session-Token", sessionToken);
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        req.Content = JsonContent.Create(new SubmitOrderRequest(
            [new CartLineRequest(menuItemId, null, [], 1, null)]));
        using var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOptions))!;
    }

    private static HttpRequestMessage CreateGuestPaymentRequest(
        Guid orderId,
        string sessionToken,
        string idempotencyKey,
        PaymentMethod method)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/public/orders/{orderId}/payments");
        req.Headers.Add("X-Guest-Session-Token", sessionToken);
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        req.Content = JsonContent.Create(new CreateGuestPaymentIntentRequest(method));
        return req;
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

    private static string ComputeHmacSha256Hex(string payload, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class MockRazorpayHttpHandler(string suffix) : HttpMessageHandler
    {
        private int _refundSeq;
        public bool SeenOrderAuthHeader { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/orders", StringComparison.OrdinalIgnoreCase))
            {
                SeenOrderAuthHeader = request.Headers.Authorization?.Scheme == "Basic";
                var json = JsonSerializer.Serialize(new
                {
                    id = $"order_mock_{suffix}_001",
                    status = "created",
                    amount = 31500
                });
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }

            if (path.EndsWith("/refund", StringComparison.OrdinalIgnoreCase))
            {
                var seq = Interlocked.Increment(ref _refundSeq);
                var json = JsonSerializer.Serialize(new
                {
                    id = $"rfnd_mock_{suffix}_{seq:D3}",
                    status = "processed"
                });
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}

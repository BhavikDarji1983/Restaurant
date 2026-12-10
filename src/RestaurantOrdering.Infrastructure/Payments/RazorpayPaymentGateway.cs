using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.Infrastructure.Payments;

public sealed class RazorpayPaymentGateway : IPaymentGateway
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<RazorpayOptions> _optionsMonitor;
    private readonly ILogger<RazorpayPaymentGateway> _logger;

    public RazorpayPaymentGateway(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<RazorpayOptions> optionsMonitor,
        ILogger<RazorpayPaymentGateway> logger)
    {
        _httpClientFactory = httpClientFactory;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    public PaymentProviderType ProviderType => PaymentProviderType.Razorpay;

    public bool IsConfigured
    {
        get
        {
            var opts = _optionsMonitor.CurrentValue;
            return opts.Enabled &&
                   !string.IsNullOrWhiteSpace(opts.KeyId) &&
                   !string.IsNullOrWhiteSpace(opts.KeySecret);
        }
    }

    public string? PublicKeyId
    {
        get
        {
            var opts = _optionsMonitor.CurrentValue;
            return string.IsNullOrWhiteSpace(opts.KeyId) ? null : opts.KeyId.Trim();
        }
    }

    public async Task<GatewayCreateOrderResult> CreateOrderAsync(
        GatewayCreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var opts = _optionsMonitor.CurrentValue;
        if (!opts.Enabled ||
            string.IsNullOrWhiteSpace(opts.KeyId) ||
            string.IsNullOrWhiteSpace(opts.KeySecret))
        {
            throw new DomainException(
                "razorpay_not_configured",
                "Online payments via Razorpay are not configured for this environment. Please choose Cash / Pay at Counter.");
        }

        var amountSubunits = Convert.ToInt64(decimal.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        var client = CreateAuthorizedClient(opts);

        var body = JsonSerializer.Serialize(new
        {
            amount = amountSubunits,
            currency = request.CurrencyCode.Trim().ToUpperInvariant(),
            receipt = request.Receipt,
            notes = new
            {
                order_id = request.OrderId.ToString("D"),
                tenant_id = request.TenantId.ToString("D"),
                branch_id = request.BranchId.ToString("D"),
                order_number = request.OrderNumber
            }
        });

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "orders")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Razorpay CreateOrder failed with status {StatusCode} for order {OrderId}.",
                (int)response.StatusCode,
                request.OrderId);
            throw new DomainException(
                "payment_gateway_error",
                "Unable to initialize payment with Razorpay. Please retry or pay with cash.");
        }

        using var doc = JsonDocument.Parse(responseText);
        var root = doc.RootElement;
        var providerOrderId = root.GetProperty("id").GetString()
            ?? throw new DomainException("payment_gateway_error", "Razorpay response did not include an order ID.");
        var status = root.TryGetProperty("status", out var statusEl) ? statusEl.GetString() ?? "created" : "created";

        return new GatewayCreateOrderResult(
            providerOrderId,
            PublicKeyId,
            amountSubunits,
            status,
            responseText);
    }

    public async Task<GatewayRefundResult> CreateRefundAsync(
        GatewayRefundRequest request,
        CancellationToken cancellationToken)
    {
        var opts = _optionsMonitor.CurrentValue;
        if (!opts.Enabled ||
            string.IsNullOrWhiteSpace(opts.KeyId) ||
            string.IsNullOrWhiteSpace(opts.KeySecret))
        {
            throw new DomainException(
                "razorpay_not_configured",
                "Razorpay credentials are required to issue an online refund.");
        }

        var amountSubunits = Convert.ToInt64(decimal.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        var client = CreateAuthorizedClient(opts);

        var body = JsonSerializer.Serialize(new
        {
            amount = amountSubunits,
            notes = new
            {
                reason = request.Reason
            }
        });

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"payments/{Uri.EscapeDataString(request.ProviderPaymentId)}/refund")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Razorpay CreateRefund failed with status {StatusCode} for payment {ProviderPaymentId}.",
                (int)response.StatusCode,
                request.ProviderPaymentId);
            throw new DomainException(
                "payment_gateway_refund_failed",
                "Razorpay declined or failed to process the refund request.");
        }

        using var doc = JsonDocument.Parse(responseText);
        var root = doc.RootElement;
        var refundId = root.GetProperty("id").GetString()
            ?? throw new DomainException("payment_gateway_refund_failed", "Razorpay refund response did not include an ID.");
        var statusStr = root.TryGetProperty("status", out var statusEl) ? statusEl.GetString() : null;

        var refundStatus = string.Equals(statusStr, "failed", StringComparison.OrdinalIgnoreCase)
            ? RefundStatus.Failed
            : string.Equals(statusStr, "pending", StringComparison.OrdinalIgnoreCase)
                ? RefundStatus.Pending
                : RefundStatus.Processed;

        return new GatewayRefundResult(refundId, refundStatus, responseText);
    }

    public ParsedWebhookEvent VerifyAndParseWebhook(
        string rawBody,
        IReadOnlyDictionary<string, string> headers)
    {
        var opts = _optionsMonitor.CurrentValue;
        if (string.IsNullOrWhiteSpace(opts.WebhookSecret))
        {
            throw new DomainException(
                "razorpay_webhook_not_configured",
                "Razorpay webhook verification secret is not configured.");
        }

        var signature = GetHeaderValue(headers, "X-Razorpay-Signature");
        if (string.IsNullOrWhiteSpace(signature) || !VerifySignature(rawBody, signature, opts.WebhookSecret))
        {
            throw new UnauthorizedAccessException("Invalid Razorpay webhook signature.");
        }

        if (string.IsNullOrWhiteSpace(rawBody))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Body"] = ["Webhook payload body is empty."]
            });
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawBody);
        }
        catch (JsonException)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Body"] = ["Webhook payload must be valid JSON."]
            });
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (!root.TryGetProperty("event", out var eventEl) ||
                eventEl.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(eventEl.GetString()))
            {
                throw new AppValidationException(new Dictionary<string, string[]>
                {
                    ["event"] = ["Webhook event name is required."]
                });
            }

            var eventName = eventEl.GetString()!.Trim();
            var eventId = GetHeaderValue(headers, "X-Razorpay-Event-Id");
            if (string.IsNullOrWhiteSpace(eventId))
            {
                eventId = "sha256:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
            }

            string? providerOrderId = null;
            string? providerPaymentId = null;
            string? providerRefundId = null;
            decimal? amount = null;
            string? currency = null;
            string? errorCode = null;
            string? errorDescription = null;
            string? refundReason = null;

            if (root.TryGetProperty("payload", out var payloadEl) && payloadEl.ValueKind == JsonValueKind.Object)
            {
                if (TryGetEntity(payloadEl, "payment", out var paymentEntity))
                {
                    providerPaymentId = GetOptionalString(paymentEntity, "id");
                    providerOrderId = GetOptionalString(paymentEntity, "order_id");
                    amount = GetOptionalMoneyFromSubunits(paymentEntity, "amount");
                    currency = GetOptionalString(paymentEntity, "currency");
                    errorCode = GetOptionalString(paymentEntity, "error_code");
                    errorDescription = GetOptionalString(paymentEntity, "error_description");
                }

                if (TryGetEntity(payloadEl, "order", out var orderEntity))
                {
                    providerOrderId ??= GetOptionalString(orderEntity, "id");
                    amount ??= GetOptionalMoneyFromSubunits(orderEntity, "amount");
                    currency ??= GetOptionalString(orderEntity, "currency");
                }

                if (TryGetEntity(payloadEl, "refund", out var refundEntity))
                {
                    providerRefundId = GetOptionalString(refundEntity, "id");
                    providerPaymentId ??= GetOptionalString(refundEntity, "payment_id");
                    amount = GetOptionalMoneyFromSubunits(refundEntity, "amount") ?? amount;
                    currency ??= GetOptionalString(refundEntity, "currency");
                    if (refundEntity.TryGetProperty("notes", out var notesEl) &&
                        notesEl.ValueKind == JsonValueKind.Object)
                    {
                        refundReason = GetOptionalString(notesEl, "reason");
                    }
                }
            }

            return new ParsedWebhookEvent(
                eventId.Trim(),
                eventName,
                providerOrderId,
                providerPaymentId,
                providerRefundId,
                amount,
                currency?.ToUpperInvariant(),
                errorCode,
                errorDescription,
                refundReason,
                rawBody);
        }
    }

    private HttpClient CreateAuthorizedClient(RazorpayOptions opts)
    {
        var client = _httpClientFactory.CreateClient("Razorpay");
        if (client.BaseAddress is null)
        {
            var baseUrl = opts.BaseUrl.EndsWith('/') ? opts.BaseUrl : opts.BaseUrl + "/";
            client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
        }

        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{opts.KeyId!.Trim()}:{opts.KeySecret!.Trim()}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return client;
    }

    private static bool VerifySignature(string rawBody, string providedSignature, string secret)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(rawBody);
        var computedHash = HMACSHA256.HashData(secretBytes, payloadBytes);
        var computedHex = Convert.ToHexString(computedHash).ToLowerInvariant();
        var normalizedProvided = providedSignature.Trim().ToLowerInvariant();

        var expectedBytes = Encoding.UTF8.GetBytes(computedHex);
        var actualBytes = Encoding.UTF8.GetBytes(normalizedProvided);

        return expectedBytes.Length == actualBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private static string? GetHeaderValue(IReadOnlyDictionary<string, string> headers, string name)
    {
        foreach (var pair in headers)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static bool TryGetEntity(JsonElement payload, string wrapperName, out JsonElement entity)
    {
        entity = default;
        return payload.TryGetProperty(wrapperName, out var wrapper) &&
               wrapper.ValueKind == JsonValueKind.Object &&
               wrapper.TryGetProperty("entity", out entity) &&
               entity.ValueKind == JsonValueKind.Object;
    }

    private static string? GetOptionalString(JsonElement el, string prop)
    {
        return el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;
    }

    private static decimal? GetOptionalMoneyFromSubunits(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Number && val.TryGetInt64(out var subunits))
        {
            return decimal.Round(subunits / 100m, 2, MidpointRounding.AwayFromZero);
        }

        return null;
    }
}

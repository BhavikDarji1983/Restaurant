using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantOrdering.API.Configuration;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingPolicies.Webhook)]
[Route("api/v{version:apiVersion}/webhooks/payments")]
public sealed class PaymentWebhooksController : ControllerBase
{
    private readonly IPaymentWebhookService _webhookService;

    public PaymentWebhooksController(IPaymentWebhookService webhookService)
    {
        _webhookService = webhookService;
    }

    [HttpPost("razorpay")]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType(typeof(WebhookProcessingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<WebhookProcessingResult>> HandleRazorpayWebhook(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var headers = Request.Headers.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);

        var result = await _webhookService.ProcessWebhookAsync(
            PaymentProviderType.Razorpay,
            rawBody,
            headers,
            cancellationToken);

        return Ok(result);
    }
}

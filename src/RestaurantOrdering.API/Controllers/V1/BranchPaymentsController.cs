using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/branches/{branchId:guid}")]
public sealed class BranchPaymentsController : ControllerBase
{
    private readonly IBranchPaymentService _paymentService;
    private readonly IValidator<RecordCashPaymentRequest> _cashValidator;
    private readonly IValidator<RefundPaymentRequest> _refundValidator;

    public BranchPaymentsController(
        IBranchPaymentService paymentService,
        IValidator<RecordCashPaymentRequest> cashValidator,
        IValidator<RefundPaymentRequest> refundValidator)
    {
        _paymentService = paymentService;
        _cashValidator = cashValidator;
        _refundValidator = refundValidator;
    }

    [HttpGet("payments")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(PagedResultDto<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<PaymentDto>>> GetBranchPayments(
        Guid tenantId,
        Guid branchId,
        [FromQuery] PaymentState? status,
        [FromQuery] PaymentMethod? method,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _paymentService.GetBranchPaymentsAsync(
            tenantId,
            branchId,
            status,
            method,
            page,
            pageSize,
            cancellationToken));
    }

    [HttpGet("orders/{orderId:guid}/payments")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> GetOrderPayments(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetOrderPaymentsAsync(tenantId, branchId, orderId, cancellationToken));
    }

    [HttpPost("orders/{orderId:guid}/payments/cash")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PaymentDto>> RecordCashPayment(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        [FromBody] RecordCashPaymentRequest? request,
        CancellationToken cancellationToken)
    {
        var payload = request ?? new RecordCashPaymentRequest();
        await _cashValidator.ValidateAndThrowAppAsync(payload, cancellationToken);

        var idempotencyKey = Request.Headers[PublicOrdersController.IdempotencyHeaderName].FirstOrDefault();
        var result = await _paymentService.RecordCashPaymentAsync(
            tenantId,
            branchId,
            orderId,
            idempotencyKey,
            payload,
            cancellationToken);

        return result.IsIdempotentReplay
            ? Ok(result.Payment)
            : StatusCode(StatusCodes.Status201Created, result.Payment);
    }

    [HttpPost("payments/{paymentId:guid}/refund")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PaymentDto>> RefundPayment(
        Guid tenantId,
        Guid branchId,
        Guid paymentId,
        [FromBody] RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        await _refundValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _paymentService.RefundPaymentAsync(tenantId, branchId, paymentId, request, cancellationToken));
    }
}

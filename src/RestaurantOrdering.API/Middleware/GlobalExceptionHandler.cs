using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.API.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail, errorCode, errors) = exception switch
        {
            AppValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                "Validation Failed",
                validationEx.Message,
                "validation_error",
                validationEx.Errors),
            DomainException domainEx => (
                StatusCodes.Status422UnprocessableEntity,
                "Domain Rule Violation",
                domainEx.Message,
                domainEx.ErrorCode,
                (IReadOnlyDictionary<string, string[]>?)null),
            NotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                "Resource Not Found",
                notFoundEx.Message,
                "not_found",
                null),
            ConflictException conflictEx => (
                StatusCodes.Status409Conflict,
                "Conflict",
                conflictEx.Message,
                "conflict",
                null),
            ForbiddenException forbiddenEx => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                forbiddenEx.Message,
                "forbidden",
                null),
            UnauthorizedAccessException unauthorizedEx => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                string.IsNullOrWhiteSpace(unauthorizedEx.Message)
                    ? "Authentication is required."
                    : unauthorizedEx.Message,
                "unauthorized",
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred",
                _environment.IsDevelopment()
                    ? exception.Message
                    : "An internal error occurred. Reference the traceId when reporting this issue.",
                "internal_error",
                null)
        };

        if (statusCode >= 500)
        {
            _logger.LogError(exception, "Unhandled exception mapped to {StatusCode}", statusCode);
        }
        else
        {
            _logger.LogWarning("Handled exception {ErrorCode} mapped to {StatusCode}: {Message}", errorCode, statusCode, exception.Message);
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.com/{statusCode}",
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;
        problemDetails.Extensions["errorCode"] = errorCode;

        if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId) &&
            correlationId is string cid)
        {
            problemDetails.Extensions["correlationId"] = cid;
        }

        if (errors is not null)
        {
            problemDetails.Extensions["errors"] = errors;
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}

using Microsoft.AspNetCore.Diagnostics;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Api.Errors;

public static class ErrorHandling
{
    public static IServiceCollection AddSafeErrors(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            // These can repeat the address or internal text.
            context.ProblemDetails.Detail = null;
            context.ProblemDetails.Instance = null;
            context.ProblemDetails.Extensions.Clear();
            context.ProblemDetails.Extensions["requestId"] = context.HttpContext.TraceIdentifier;
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }
}

/// <summary>
/// Turns any unexpected exception into a generic answer. The log keeps the exception type and request ID.
/// The message is left out because it can contain user or configuration data.
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var status = exception switch
        {
            // The framework uses this type for requests it refuses, such as an oversized body.
            BadHttpRequestException badRequest => badRequest.StatusCode,
            DomainRuleException => StatusCodes.Status422UnprocessableEntity,
            ClaimConflictException => StatusCodes.Status409Conflict,
            _ when DatabaseErrors.IsBenefitUsedUp(exception) => StatusCodes.Status422UnprocessableEntity,
            _ when DatabaseErrors.IsOverLimit(exception) => StatusCodes.Status422UnprocessableEntity,
            _ when DatabaseErrors.IsConflict(exception) => StatusCodes.Status409Conflict,
            _ when DatabaseErrors.IsBusy(exception) => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogFailure(logger, exception.GetType().FullName ?? "Unknown", httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = status;
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            // A broken business rule is explained; its message is written for the user.
            ProblemDetails = { Status = status, Title = Explain(exception) },
        });
        return true;
    }

    private static string? Explain(Exception exception) => exception switch
    {
        DomainRuleException or ClaimConflictException => exception.Message,
        _ when DatabaseErrors.IsBenefitUsedUp(exception) => "Another decision has just used this benefit, so less is left. Reload the page to see how much.",
        _ when DatabaseErrors.IsOverLimit(exception) => "This is more than what is left of the member's yearly limit.",
        _ when DatabaseErrors.IsBusy(exception) => "The system is busy. Reload the page to see the current state, then try again.",
        _ => null,
    };

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error,
        Message = "Unhandled {ExceptionType}. Request {RequestId}")]
    private static partial void LogFailure(ILogger logger, string exceptionType, string requestId);
}

using Microsoft.AspNetCore.Diagnostics;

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

        // The framework uses this type for requests it refuses, such as an oversized body.
        var status = exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode
            : StatusCodes.Status500InternalServerError;

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogFailure(logger, exception.GetType().FullName ?? "Unknown", httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = status;
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = status },
        });
        return true;
    }

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error,
        Message = "Unhandled {ExceptionType}. Request {RequestId}")]
    private static partial void LogFailure(ILogger logger, string exceptionType, string requestId);
}

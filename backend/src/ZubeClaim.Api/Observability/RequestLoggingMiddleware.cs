using System.Diagnostics;

namespace ZubeClaim.Api.Observability;

/// <summary>
/// Writes one line per request. It records the route pattern, never the real address, query string,
/// headers or body, because those can contain personal or secret values.
/// </summary>
public sealed partial class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(no route)";
        try
        {
            await next(context);
        }
        finally
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                var method = SafeMethod(context.Request.Method);
                var elapsedMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                LogRequest(logger, method, route, context.Response.StatusCode, elapsedMs, context.TraceIdentifier);
            }
        }
    }

    // The method is free text sent by the caller, so only known names are logged.
    private static string SafeMethod(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsPost(method) || HttpMethods.IsPut(method) ||
        HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method) || HttpMethods.IsHead(method) ||
        HttpMethods.IsOptions(method)
            ? HttpMethods.GetCanonicalizedValue(method)
            : "OTHER";

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information,
        Message = "HTTP {Method} {Route} returned {StatusCode} in {ElapsedMs} ms. Request {RequestId}")]
    private static partial void LogRequest(
        ILogger logger, string method, string route, int statusCode, long elapsedMs, string requestId);
}

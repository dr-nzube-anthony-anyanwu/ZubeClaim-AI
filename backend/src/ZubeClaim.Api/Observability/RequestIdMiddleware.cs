using System.Text.RegularExpressions;

namespace ZubeClaim.Api.Observability;

/// <summary>
/// Gives every request an ID that appears in the response, the logs and any error, so one problem can be
/// traced. A caller's ID is kept only if it has a strict format; this stops forged log entries.
/// </summary>
public sealed partial class RequestIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Request-ID";

    public Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[HeaderName];
        context.TraceIdentifier = supplied.Count == 1 && supplied[0] is { } value && AllowedFormat().IsMatch(value)
            ? value
            : Guid.NewGuid().ToString("N");

        context.Response.OnStarting(static state =>
        {
            var current = (HttpContext)state;
            current.Response.Headers[HeaderName] = current.TraceIdentifier;
            return Task.CompletedTask;
        }, context);

        return next(context);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9-]{8,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedFormat();
}

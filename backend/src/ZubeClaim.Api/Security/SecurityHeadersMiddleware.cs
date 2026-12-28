namespace ZubeClaim.Api.Security;

/// <summary>Adds defensive headers to every response, including errors.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        // OnStarting runs just before the response is sent, so error handling cannot remove these.
        context.Response.OnStarting(static state =>
        {
            var headers = ((HttpContext)state).Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            // The API returns data, never pages, so a browser should load nothing from it.
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            headers.CacheControl = "no-store";
            return Task.CompletedTask;
        }, context);

        return next(context);
    }
}

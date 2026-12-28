using Microsoft.AspNetCore.Antiforgery;

namespace ZubeClaim.Api.Security;

/// <summary>
/// Every change must carry a token that only our own pages can read. Another website can make your browser send a
/// request, but it cannot read the token, so the request is refused. No endpoint can opt out.
/// </summary>
public sealed class RequestForgeryMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public const string TokenHeader = "X-CSRF-TOKEN";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var changesSomething = !(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) ||
            HttpMethods.IsOptions(context.Request.Method));
        if (changesSomething && !(context.Request.IsHttps && await antiforgery.IsRequestValidAsync(context)))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        await next(context);
    }
}

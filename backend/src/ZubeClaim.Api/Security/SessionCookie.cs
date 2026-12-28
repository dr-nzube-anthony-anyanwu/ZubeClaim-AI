using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ZubeClaim.Infrastructure.Identity;

namespace ZubeClaim.Api.Security;

/// <summary>
/// The sign-in cookie. It carries two IDs and nothing else; roles are read from the database on every request.
/// "__Host-" makes the browser refuse it unless it is Secure and belongs to exactly this site.
/// </summary>
public static class SessionCookie
{
    public const string Name = "__Host-zubeclaim";
    private const string SessionClaim = "sid";

    public static void Configure(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = Name;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.Path = "/";
        options.ExpireTimeSpan = UserSession.TotalLimit;
        options.SlidingExpiration = false;
        // This is an API: answer with a status instead of sending the browser to a page.
        options.Events.OnRedirectToLogin = context => Answer(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Answer(context, StatusCodes.Status403Forbidden);
        options.Events.OnValidatePrincipal = ConfirmAsync;
    }

    public static Task SignInAsync(HttpContext context, UserSession session)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()),
                new Claim(SessionClaim, session.Id.ToString()),
            ], CookieAuthenticationDefaults.AuthenticationScheme);
        return context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }

    private static async Task ConfirmAsync(CookieValidatePrincipalContext context)
    {
        if (Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) &&
            Guid.TryParse(context.Principal?.FindFirstValue(SessionClaim), out var sessionId) &&
            await context.HttpContext.RequestServices.GetRequiredService<AccountService>()
                .FindActorAsync(userId, sessionId, context.HttpContext.RequestAborted) is { } actor)
        {
            ActorAccessor.Set(context.HttpContext, actor);
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static Task Answer(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}

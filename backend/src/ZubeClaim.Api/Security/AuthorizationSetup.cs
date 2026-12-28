using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace ZubeClaim.Api.Security;

public static class AuthorizationSetup
{
    /// <summary>
    /// Default deny (ADR-011). The fallback policy covers every endpoint that has no security setting,
    /// so forgetting an attribute closes an endpoint instead of exposing it.
    /// </summary>
    public static IServiceCollection AddDefaultDenyAuthorization(this IServiceCollection services)
    {
        services.AddAuthentication(ClosedAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ClosedAuthenticationHandler>(
                ClosedAuthenticationHandler.SchemeName, configureOptions: null);

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}

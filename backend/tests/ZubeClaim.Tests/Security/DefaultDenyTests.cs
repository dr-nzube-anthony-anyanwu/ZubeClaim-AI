using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Api.Health;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Security;

public sealed class DefaultDenyTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // {"alg":"none"} and {"sub":"admin"}: a classic forged token with no signature.
    private const string UnsignedAdminToken = "Bearer " + "eyJhbGciOiJub25lIn0" + "." + "eyJzdWIiOiJhZG1pbiJ9" + ".";

    [Theory]
    [InlineData(FoundationEndpoints.ProtectedPath)]
    [InlineData(TestEndpoints.Forgotten)]
    [InlineData(TestEndpoints.NeedsPermission)]
    [InlineData("/address/that/does/not/exist")]
    public async Task Anonymous_request_is_refused(string path)
    {
        await using var factory = new ApiFactory { ExtraEndpoints = new TestEndpoints() };
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("should never be public", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Theory]
    [InlineData("Authorization", UnsignedAdminToken)]
    [InlineData("Authorization", "Basic YWRtaW46YWRtaW4=")]
    [InlineData("Cookie", ".AspNetCore.Identity.Application=forged; session=admin")]
    [InlineData("X-MS-CLIENT-PRINCIPAL", "admin")]
    [InlineData("X-Forwarded-User", "admin")]
    [InlineData("X-Original-URL", "/health/live")]
    public async Task Made_up_credentials_are_refused(string header, string value)
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, FoundationEndpoints.ProtectedPath);
        Assert.True(request.Headers.TryAddWithoutValidation(header, value));

        using var response = await client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Only_the_listed_addresses_are_public()
    {
        await using var factory = new ApiFactory { ExtraEndpoints = new TestEndpoints() };

        var publicRoutes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .Order();

        Assert.Equal(["/api/v1/access-requests", "/api/v1/auth/accept-invitation", "/api/v1/auth/csrf", "/api/v1/auth/finish-reset", "/api/v1/auth/sign-in",
            HealthEndpoints.LivePath, HealthEndpoints.ReadyPath], publicRoutes);
    }

    [Fact]
    public async Task Signed_in_user_gets_through_but_still_needs_permission()
    {
        await using var factory = new ApiFactory { AllowTestSignIn = true, ExtraEndpoints = new TestEndpoints() };
        using var client = factory.CreateClient();

        using var allowed = await client.GetAsync(FoundationEndpoints.ProtectedPath, Cancel);
        using var refused = await client.GetAsync(TestEndpoints.NeedsPermission, Cancel);

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task The_real_api_has_only_the_cookie_sign_in_method()
    {
        await using var factory = new ApiFactory { EnvironmentName = "Production" };

        var schemes = await factory.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.Equal(CookieAuthenticationDefaults.AuthenticationScheme, Assert.Single(schemes).Name);
    }

    [Fact]
    public async Task Test_address_is_not_mapped_in_production()
    {
        await using var factory = new ApiFactory { EnvironmentName = "Production", AllowTestSignIn = true };
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(FoundationEndpoints.ProtectedPath, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

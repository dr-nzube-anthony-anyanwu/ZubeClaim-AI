using System.Net;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Api.Health;
using ZubeClaim.Api.Security;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Security;

public sealed class ResponseHeaderTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", HealthEndpoints.LivePath, 200)]
    [InlineData("GET", FoundationEndpoints.ProtectedPath, 204)]
    [InlineData("GET", TestEndpoints.NeedsPermission, 403)]
    [InlineData("GET", "/missing", 404)]
    [InlineData("POST", "/test/fails/1", 500)]
    public async Task Every_kind_of_response_has_the_security_headers(string method, string path, int status)
    {
        await using var factory = new ApiFactory { AllowTestSignIn = true, ExtraEndpoints = new TestEndpoints() };
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request, Cancel);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("nosniff", Single(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Single(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Single(response, "Referrer-Policy"));
        Assert.Equal("same-origin", Single(response, "Cross-Origin-Resource-Policy"));
        Assert.Equal("no-store", Single(response, "Cache-Control"));
        Assert.Contains("default-src 'none'", Single(response, "Content-Security-Policy"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_website_gets_no_cross_origin_permission()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, HealthEndpoints.LivePath);
        request.Headers.Add("Origin", "https://attacker.example");

        using var response = await client.SendAsync(request, Cancel);

        Assert.DoesNotContain(response.Headers, header =>
            header.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Unknown_host_name_is_refused_without_detail()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, HealthEndpoints.LivePath);
        request.Headers.Host = "attacker.example";

        using var response = await client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(Cancel));
    }

    [Theory]
    [InlineData(RequestLimits.MaxBodyBytes, 200)]
    [InlineData(RequestLimits.MaxBodyBytes + 1, 413)]
    public async Task Body_size_limit_is_enforced_by_the_real_server(long size, int expected)
    {
        await using var factory = new ApiFactory { AllowTestSignIn = true, ExtraEndpoints = new TestEndpoints() };
        factory.UseKestrel(0);
        factory.StartServer();
        using var client = factory.CreateClient();
        using var body = new ByteArrayContent(new byte[size]);

        using var response = await client.PostAsync(TestEndpoints.ReadsBody, body, Cancel);

        Assert.Equal(expected, (int)response.StatusCode);
    }

    private static string Single(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues(name));
}

using System.Text.Json;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Errors;

public sealed class SafeErrorTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false, "GET", FoundationEndpoints.ProtectedPath, 401)]
    [InlineData(true, "GET", TestEndpoints.NeedsPermission, 403)]
    [InlineData(true, "GET", "/private/patient-name", 404)]
    [InlineData(true, "POST", "/test/fails/patient-name", 500)]
    public async Task Errors_share_one_safe_format(bool signedIn, string method, string path, int status)
    {
        // Development is the most talkative environment, so it is the stricter test.
        await using var factory = new ApiFactory
        {
            EnvironmentName = "Development", AllowTestSignIn = signedIn, ExtraEndpoints = new TestEndpoints(),
        };
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request, Cancel);
        var text = await response.Content.ReadAsStringAsync(Cancel);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(text);
        Assert.Equal(["requestId", "status", "title", "type"],
            json.RootElement.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal(response.Headers.GetValues("X-Request-ID").Single(),
            json.RootElement.GetProperty("requestId").GetString());
        foreach (var secret in new[] { TestEndpoints.ExceptionMarker, "hunter2", "patient-name", "Exception", " at ZubeClaim", ".cs" })
        {
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
        }
    }
}

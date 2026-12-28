using Microsoft.Extensions.Logging;
using ZubeClaim.Api.Health;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Observability;

public sealed class PrivateLoggingTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Marker_secrets_never_reach_the_logs()
    {
        await using var factory = new ApiFactory { AllowTestSignIn = true, ExtraEndpoints = new TestEndpoints() };
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/test/fails/CANARY-ROUTE?token=CANARY-QUERY")
        {
            Content = new StringContent("CANARY-BODY"),
        };
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer CANARY-TOKEN");
        request.Headers.TryAddWithoutValidation("Cookie", "session=CANARY-COOKIE");
        request.Headers.TryAddWithoutValidation("User-Agent", "CANARY-AGENT");
        request.Headers.TryAddWithoutValidation("X-Request-ID", "CANARY bad id\t");

        using var response = await client.SendAsync(request, Cancel);

        // First prove that logging works, or an empty log would pass this test.
        Assert.Contains("Unhandled System.InvalidOperationException", factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("CANARY", factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("test-only", factory.Logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_log_uses_the_route_pattern_and_the_request_id()
    {
        await using var factory = new ApiFactory { AllowTestSignIn = true, ExtraEndpoints = new TestEndpoints() };
        using var client = factory.CreateClient();

        using var response = await client.PostAsync("/test/fails/123", content: null, Cancel);

        var id = response.Headers.GetValues("X-Request-ID").Single();
        var entry = Assert.Single(factory.Logs.Entries, line => line.Contains("|1001|", StringComparison.Ordinal));
        Assert.Contains("HTTP POST /test/fails/{id} returned 500", entry, StringComparison.Ordinal);
        Assert.Contains(id, entry, StringComparison.Ordinal);
        Assert.Contains(factory.Logs.Entries, line =>
            line.Contains("|1002|", StringComparison.Ordinal) && line.Contains(id, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("abc12345-trace", true)]
    [InlineData("short", false)]
    [InlineData("has spaces inside", false)]
    [InlineData("<script>alert(1)</script>", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    public async Task Only_well_formed_request_ids_are_kept(string supplied, bool kept)
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, HealthEndpoints.LivePath);
        request.Headers.TryAddWithoutValidation("X-Request-ID", supplied);

        using var response = await client.SendAsync(request, Cancel);

        var returned = response.Headers.GetValues("X-Request-ID").Single();
        Assert.Equal(kept, returned == supplied);
        Assert.Matches(@"\A[A-Za-z0-9-]{8,64}\z", returned);
    }

    [Fact]
    public async Task Unusual_methods_are_not_copied_into_the_log()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod("FORGED"), "/");

        using var response = await client.SendAsync(request, Cancel);

        Assert.Contains("HTTP OTHER", factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("FORGED", factory.Logs.AllText, StringComparison.Ordinal);
    }
}

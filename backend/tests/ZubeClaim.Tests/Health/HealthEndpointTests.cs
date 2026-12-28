using System.Net;
using ZubeClaim.Api.Health;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Health;

public sealed class HealthEndpointTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(HealthEndpoints.LivePath, true, HttpStatusCode.OK, "{\"status\":\"healthy\"}")]
    [InlineData(HealthEndpoints.LivePath, false, HttpStatusCode.OK, "{\"status\":\"healthy\"}")]
    [InlineData(HealthEndpoints.ReadyPath, true, HttpStatusCode.OK, "{\"status\":\"healthy\"}")]
    [InlineData(HealthEndpoints.ReadyPath, false, HttpStatusCode.ServiceUnavailable, "{\"status\":\"unavailable\"}")]
    public async Task Health_reports_one_word(string path, bool databaseReady, HttpStatusCode status, string body)
    {
        await using var factory = new ApiFactory { DatabaseReady = databaseReady };
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, Cancel);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(body, await response.Content.ReadAsStringAsync(Cancel));
    }
}

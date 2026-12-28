using System.Net;
using System.Net.NetworkInformation;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Configuration;

/// <summary>Runs the compiled API as its own process in Production mode.</summary>
public sealed class RealProcessTests
{
    private const string Secret = "CANARY-PASSWORD";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, "is missing")]
    [InlineData("Host=127.0.0.1;Database=d;Username=postgres;Password=" + Secret, "administrator")]
    public async Task Bad_required_configuration_stops_startup_with_a_safe_message(string? setting, string expected)
    {
        await using var api = ApiProcess.Start(setting);

        var exitCode = await api.WaitForExitAsync();

        Assert.Equal(1, exitCode);
        Assert.Contains("ConnectionStrings:ZubeClaim", api.Output, StringComparison.Ordinal);
        Assert.Contains(expected, api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", api.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Database_outage_fails_readiness_but_the_api_keeps_running()
    {
        await using var api = ApiProcess.Start(
            $"Host=127.0.0.1;Port=1;Database=zubeclaim;Username=zubeclaim_app;Password={Secret}");
        await api.WaitUntilLiveAsync();

        for (var i = 0; i < 3; i++)
        {
            using var ready = await api.Client.GetAsync("/health/ready", Cancel);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
            Assert.Equal("{\"status\":\"unavailable\"}", await ready.Content.ReadAsStringAsync(Cancel));
        }

        using var live = await api.Client.GetAsync("/health/live", Cancel);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.False(live.Headers.Contains("Server"));
        Assert.False(api.HasExited);
        Assert.DoesNotContain(Secret, api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("zubeclaim_app", api.Output, StringComparison.Ordinal);
        Assert.Single(api.Output.Split('\n'), line => line.Contains("Database is unavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Settings_file_is_used_even_when_started_from_another_folder()
    {
        await using var api = ApiProcess.Start(ApiFactory.UnreachableDatabase);
        await api.WaitUntilLiveAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Host = "attacker.example";

        using var response = await api.Client.SendAsync(request, Cancel);

        // The list of allowed host names exists only in appsettings.json.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Api_listens_only_on_this_computer()
    {
        await using var api = ApiProcess.Start(ApiFactory.UnreachableDatabase);
        await api.WaitUntilLiveAsync();

        var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Where(endpoint => endpoint.Port == api.Port).ToList();

        Assert.NotEmpty(listeners);
        Assert.All(listeners, endpoint => Assert.True(IPAddress.IsLoopback(endpoint.Address), endpoint.ToString()));
    }
}

using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Configuration;

public sealed class KeyProtectionTests
{
    [Fact]
    public async Task Several_problems_at_once_are_all_reported_safely()
    {
        await using var api = ApiProcess.Start(connectionString: null, "CANARY-PASSWORD");

        Assert.Equal(1, await api.WaitForExitAsync());
        Assert.Contains("ConnectionStrings:ZubeClaim", api.Output, StringComparison.Ordinal);
        Assert.Contains("KeyProtection:CertificatePath", api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("CANARY", api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", api.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unusable_certificate_stops_startup_without_revealing_the_password()
    {
        await using var api = ApiProcess.Start(ApiFactory.UnreachableDatabase, "CANARY-PASSWORD");

        Assert.Equal(1, await api.WaitForExitAsync());
        Assert.Contains("KeyProtection:CertificatePath", api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("CANARY", api.Output, StringComparison.Ordinal);
    }
}

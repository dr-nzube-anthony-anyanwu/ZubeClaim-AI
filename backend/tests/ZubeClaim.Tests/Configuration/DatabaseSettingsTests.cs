using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Tests.Configuration;

public sealed class DatabaseSettingsTests
{
    private const string Secret = "CANARY-PASSWORD";

    [Fact]
    public void Complete_settings_are_accepted()
    {
        var result = Validate($"Host=127.0.0.1;Port=5433;Database=zubeclaim;Username=zubeclaim_app;Password={Secret}");
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null, "is missing")]
    [InlineData("   ", "is missing")]
    [InlineData("Host=h;Database=d;Username=u", "has no Password")]
    [InlineData("Database=d;Username=u;Password=" + Secret, "has no Host")]
    [InlineData("Host=h;Username=u;Password=" + Secret, "has no Database")]
    [InlineData("Host=h;Database=d;Password=" + Secret, "has no Username")]
    [InlineData("Host=h;Port=abc;Password=" + Secret, "not a valid connection string")]
    [InlineData(Secret, "not a valid connection string")]
    [InlineData("Host=h;" + Secret + "=x", "not a valid connection string")]
    [InlineData("Host=h;Database=d;Username=postgres;Password=" + Secret, "administrator")]
    [InlineData("Host=h;Database=d;Username=ZubeClaim_Admin;Password=" + Secret, "administrator")]
    public void Bad_settings_are_explained_without_repeating_them(string? connectionString, string expected)
    {
        var result = Validate(connectionString);

        Assert.True(result.Failed);
        Assert.Contains(expected, result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("CANARY", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string? value) =>
        new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = value });
}

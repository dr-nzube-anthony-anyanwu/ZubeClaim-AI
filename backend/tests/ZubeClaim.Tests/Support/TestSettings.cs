using Microsoft.Extensions.Configuration;
using Npgsql;

namespace ZubeClaim.Tests.Support;

/// <summary>Settings written by scripts/setup-local-db.sh. Missing settings fail tests; they never skip quietly.</summary>
public static class TestSettings
{
    private static readonly IConfiguration Settings = new ConfigurationBuilder()
        .AddUserSecrets(typeof(TestSettings).Assembly)
        .Build();

    public static string AppDatabase => Database("ZubeClaim");
    public static string WorkerDatabase => Database("Worker");
    public static string MigrationDatabase => Database("Migrations");
    public static string CertificatePath => Require("KeyProtection:CertificatePath");
    public static string CertificatePassword => Require("KeyProtection:CertificatePassword");

    private static string Database(string name)
    {
        var value = Require("ConnectionStrings:" + name);
        Assert.True(new NpgsqlConnectionStringBuilder(value).Database == "zubeclaim_test",
            "Tests may use only the zubeclaim_test database.");
        return value;
    }

    private static string Require(string key)
    {
        var value = Settings[key];
        Assert.False(string.IsNullOrEmpty(value), $"'{key}' is not set up. Run scripts/setup-local-db.sh.");
        return value;
    }
}

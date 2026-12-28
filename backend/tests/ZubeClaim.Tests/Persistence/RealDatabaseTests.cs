using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ZubeClaim.Infrastructure.Persistence;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Persistence;

/// <summary>
/// Uses the real PostgreSQL test database. If it is missing these tests fail; they never skip quietly.
/// </summary>
public sealed class RealDatabaseTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static string ConnectionString
    {
        get
        {
            var value = new ConfigurationBuilder()
                .AddUserSecrets<RealDatabaseTests>()
                .AddEnvironmentVariables("ZUBECLAIM_TEST_")
                .Build().GetConnectionString("ZubeClaim");
            Assert.False(string.IsNullOrEmpty(value), "Test database is not set up. Run scripts/setup-local-db.sh.");
            Assert.True(new NpgsqlConnectionStringBuilder(value).Database == "zubeclaim_test",
                "Tests may use only the zubeclaim_test database.");
            return value;
        }
    }

    [Fact]
    public async Task Api_reports_ready_with_the_real_database()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:ZubeClaim", ConnectionString);
        });
        using var client = factory.CreateClient();

        Assert.Equal("{\"status\":\"healthy\"}", await client.GetStringAsync("/health/ready", Cancel));

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ZubeClaimDbContext>();
        Assert.True(await context.Database.CanConnectAsync(Cancel));
    }

    [Fact]
    public async Task Wrong_password_means_unavailable_and_is_not_revealed()
    {
        var wrong = new NpgsqlConnectionStringBuilder(ConnectionString) { Password = "CANARY-WRONG" };
        await using var api = ApiProcess.Start(wrong.ConnectionString);
        await api.WaitUntilLiveAsync();

        using var response = await api.Client.GetAsync("/health/ready", Cancel);

        Assert.Equal(503, (int)response.StatusCode);
        Assert.Equal("{\"status\":\"unavailable\"}", await response.Content.ReadAsStringAsync(Cancel));
        Assert.Contains("Reason: 28P01", api.Output, StringComparison.Ordinal); // PostgreSQL: invalid password
        Assert.DoesNotContain("CANARY-WRONG", api.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Application_role_has_no_special_rights()
    {
        await using var source = NpgsqlDataSource.Create(ConnectionString);
        await using var command = source.CreateCommand("""
            SELECT rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls
                   OR EXISTS (SELECT FROM pg_auth_members WHERE member = pg_roles.oid)
                   OR EXISTS (SELECT FROM pg_database WHERE datdba = pg_roles.oid)
            FROM pg_roles WHERE rolname = current_user AND current_user = 'zubeclaim_app'
            """);

        Assert.Equal(false, await command.ExecuteScalarAsync(Cancel));
    }

    [Theory]
    [InlineData("CREATE TABLE public.should_fail (id int)")]
    [InlineData("CREATE TEMP TABLE should_fail (id int)")]
    [InlineData("CREATE SCHEMA should_fail")]
    [InlineData("CREATE DATABASE should_fail")]
    [InlineData("CREATE ROLE should_fail")]
    [InlineData("SET ROLE zubeclaim_admin")]
    [InlineData("ALTER ROLE zubeclaim_app BYPASSRLS")]
    [InlineData("SELECT rolpassword FROM pg_authid")]
    [InlineData("SELECT pg_read_file('/etc/passwd')")]
    [InlineData("COPY (SELECT 1) TO PROGRAM 'true'")]
    public async Task Application_role_is_refused(string sql)
    {
        await using var source = NpgsqlDataSource.Create(ConnectionString);
        await using var command = source.CreateCommand(sql);

        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task Application_role_cannot_open_the_administration_database()
    {
        var other = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(other.ConnectionString);

        var error = await Assert.ThrowsAsync<PostgresException>(() => connection.OpenAsync(Cancel));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Tenancy;

/// <summary>
/// Talks to PostgreSQL directly with the API's own account, skipping every check in the API.
/// This is what an attacker would have after finding a flaw in our code.
/// </summary>
public sealed class RowSecurityTests
{
    private static readonly string[] Tables =
        ["app.organizations", "app.staff_memberships", "app.invitations", "app.insured_members", "app.audit_events", "app.member_invitations"];
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_an_identity_every_table_looks_empty()
    {
        await World.InsuredMemberAsync(await World.OrganizationAsync(OrganizationType.Insurer));
        await using var source = NpgsqlDataSource.Create(TestSettings.AppDatabase);
        foreach (var table in Tables)
        {
            await using var command = source.CreateCommand($"SELECT count(*) FROM {table}");
            Assert.Equal(0L, await command.ExecuteScalarAsync(Cancel));
        }
    }

    [Fact]
    public async Task Claiming_an_organization_without_membership_shows_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var insurer = await World.OrganizationAsync(OrganizationType.Insurer);
        await World.InsuredMemberAsync(insurer);
        var staff = await world.PersonAsync();
        await World.JoinAsync(staff, insurer, StaffRole.ClaimsReviewer);
        var outsider = await world.PersonAsync();

        Assert.Equal(1L, await AskAsync(staff.UserId, insurer.Id, "SELECT count(*) FROM app.insured_members"));
        Assert.Equal(0L, await AskAsync(outsider.UserId, insurer.Id, "SELECT count(*) FROM app.insured_members"));
        Assert.Equal(0L, await AskAsync(outsider.UserId, insurer.Id, "SELECT count(*) FROM app.organizations"));
        Assert.Equal(0L, await AskAsync(null, insurer.Id, "SELECT count(*) FROM app.insured_members"));
    }

    [Fact]
    public async Task Reused_connection_forgets_the_previous_person()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var insurer = await World.OrganizationAsync(OrganizationType.Insurer);
        await World.InsuredMemberAsync(insurer);
        var staff = await world.PersonAsync();
        await World.JoinAsync(staff, insurer, StaffRole.ClaimsReviewer);
        var onlyOne = new NpgsqlConnectionStringBuilder(TestSettings.AppDatabase) { MaxPoolSize = 1, NoResetOnClose = true };
        await using var source = NpgsqlDataSource.Create(onlyOne.ConnectionString);

        foreach (var commit in new[] { true, false })
        {
            int process;
            await using (var connection = await source.OpenConnectionAsync(Cancel))
            await using (var transaction = await connection.BeginTransactionAsync(Cancel))
            {
                process = connection.ProcessID;
                await SetAsync(connection, staff.UserId, insurer.Id);
                Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM app.insured_members"));
                await (commit ? transaction.CommitAsync(Cancel) : transaction.RollbackAsync(Cancel));
            }

            await using var next = await source.OpenConnectionAsync(Cancel);
            Assert.Equal(process, next.ProcessID); // the same connection, reused
            Assert.Equal(0L, await ScalarAsync(next, "SELECT count(*) FROM app.insured_members"));
        }
    }

    [Fact]
    public async Task Our_own_transaction_helper_leaves_no_identity_behind()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var insurer = await World.OrganizationAsync(OrganizationType.Insurer);
        await World.InsuredMemberAsync(insurer);
        var staff = await new World(factory).PersonAsync();
        await World.JoinAsync(staff, insurer, StaffRole.ClaimsReviewer);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZubeClaimDbContext>();
        await database.Database.OpenConnectionAsync(Cancel); // keeps one connection for the whole test

        var inside = await scope.ServiceProvider.GetRequiredService<ActorTransaction>()
            .RunAsync(staff.UserId, insurer.Id, context => context.InsuredMembers.CountAsync(Cancel), Cancel);

        Assert.Equal(1, inside);
        Assert.Equal(0, await database.InsuredMembers.CountAsync(Cancel));
    }

    [Fact]
    public async Task Database_itself_refuses_self_promotion_and_uninvited_membership()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var clerk = await world.PersonAsync();
        var clerkMembership = await World.JoinAsync(clerk, clinic, StaffRole.ProviderClerk);
        var admin = await world.PersonAsync();
        var adminMembership = await World.JoinAsync(admin, clinic, StaffRole.ProviderAdmin);
        var outsider = await world.PersonAsync();
        const string promote = "WITH changed AS (UPDATE app.staff_memberships SET role = 'PlatformOperator' WHERE id = '{0}' RETURNING 1) SELECT count(*) FROM changed";

        Assert.Equal(0L, await AskAsync(clerk.UserId, clinic.Id, string.Format(null, promote, clerkMembership.Id)));
        Assert.Equal(0L, await AskAsync(clerk.UserId, clinic.Id, string.Format(null, promote, adminMembership.Id)));
        Assert.Equal(0L, await AskAsync(admin.UserId, clinic.Id, string.Format(null, promote, adminMembership.Id)));

        var join = $"INSERT INTO app.staff_memberships (id, user_id, organization_id, role, status, created_at) VALUES (gen_random_uuid(), '{outsider.UserId}', '{clinic.Id}', 'ProviderAdmin', 'Active', now())";
        var error = await Assert.ThrowsAsync<PostgresException>(() => AskAsync(outsider.UserId, clinic.Id, join));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task Every_app_table_has_row_security()
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.AppDatabase);
        await using var command = source.CreateCommand(
            "SELECT relname FROM pg_class WHERE relnamespace = 'app'::regnamespace AND relkind = 'r' AND NOT relrowsecurity");
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var unprotected = new List<string>();
        while (await reader.ReadAsync(Cancel))
        {
            unprotected.Add(reader.GetString(0));
        }

        Assert.Equal(["migrations"], unprotected); // the list of applied changes; the API has no access to it
    }

    private static async Task<object?> AskAsync(Guid? user, Guid? organization, string sql)
    {
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await SetAsync(connection, user, organization);
        return await ScalarAsync(connection, sql);
    }

    private static async Task SetAsync(NpgsqlConnection connection, Guid? user, Guid? organization)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', $1, true), set_config('app.org_id', $2, true)", connection);
        command.Parameters.AddWithValue(user?.ToString() ?? string.Empty);
        command.Parameters.AddWithValue(organization?.ToString() ?? string.Empty);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Cancel);
    }
}

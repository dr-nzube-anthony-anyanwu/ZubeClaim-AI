using System.Net;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Claims;

public sealed class ClaimSeparationTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Other_clinics_and_insurers_cannot_see_or_touch_a_claim()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        var id = await desk.UnderReviewAsync();
        var draft = await desk.DraftAsync();

        foreach (var client in new[] { other.Clerk, other.Reviewer, other.Insurer.Admin })
        {
            Assert.Equal(HttpStatusCode.NotFound, await client.StatusAsync($"/api/v1/claims/{id}"));
            Assert.Equal(0, (await client.JsonAsync("/api/v1/claims")).GetArrayLength());
        }

        await ClaimDesk.ExpectAsync(other.Clerk, $"{draft}/content", new { version = 2, lines = new[] { ClaimDesk.Line() } }, HttpStatusCode.NotFound);
        await ClaimDesk.ExpectAsync(other.Clerk, $"{draft}/submit", new { revision = 1 }, HttpStatusCode.NotFound);
        await ClaimDesk.ExpectAsync(other.Clerk, $"{draft}/cancel", new { version = 2 }, HttpStatusCode.NotFound);
        await ClaimDesk.ExpectAsync(other.Reviewer, $"{id}/ask", new { version = 4, message = "Not my claim." }, HttpStatusCode.NotFound);
        await ClaimDesk.ExpectAsync(other.Insurer.Admin, $"{id}/release", new { version = 4 }, HttpStatusCode.NotFound);
        using var stolenCheck = await desk.CreateAsync(await desk.CheckAsync(), Guid.NewGuid(), other.Clerk);
        Assert.Equal(HttpStatusCode.NotFound, stolenCheck.StatusCode);
    }

    [Fact]
    public async Task Each_insurer_role_sees_only_what_it_needs()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var world = new World(factory);
        var (settlementClient, _, _) = await world.StaffAsync(desk.Insurer.Organization, StaffRole.SettlementOfficer);
        var (platformClient, _, _) = await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator);
        using var settlement = settlementClient;
        using var platform = platformClient;
        var id = await desk.UnderReviewAsync();

        Assert.Equal(HttpStatusCode.NotFound, await settlement.StatusAsync($"/api/v1/claims/{id}")); // nothing to pay yet
        Assert.Equal(HttpStatusCode.Forbidden, await platform.StatusAsync($"/api/v1/claims/{id}"));
        foreach (var client in new[] { settlement, desk.Insurer.Admin })
        {
            await ClaimDesk.ExpectAsync(client, $"{id}/take", new { version = 4 }, HttpStatusCode.Forbidden);
        }

        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "15000.00");
        Assert.Equal(HttpStatusCode.OK, await settlement.StatusAsync($"/api/v1/claims/{id}"));
    }

    [Fact]
    public async Task Reviewer_cannot_decide_a_claim_about_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var reviewerId = await UserIdAsync(desk.Reviewer);
        await using var setup = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var link = setup.CreateCommand($"UPDATE app.insured_members SET user_id = '{reviewerId}' WHERE id = '{desk.Insurer.MemberId}'");
        await link.ExecuteNonQueryAsync(Cancel);

        var id = await desk.SubmittedAsync();
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take", HttpStatusCode.UnprocessableEntity);
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take");
    }

    [Fact]
    public async Task Database_refuses_shortcuts_even_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.UnderReviewAsync();
        var reviewer = await UserIdAsync(desk.Reviewer);
        var second = await UserIdAsync(desk.SecondReviewer);
        var clerk = await UserIdAsync(desk.Clerk);
        var (insurer, clinic) = (desk.Insurer.Organization.Id, desk.Insurer.Clinic.Id);

        // Approving without a recorded decision, jumping a step, skipping a version.
        await RefusedAsync(reviewer, insurer, $"UPDATE app.claims SET state = 'Approved', version = version + 1 WHERE id = '{id}'", "ZC003");
        await RefusedAsync(clerk, clinic, $"UPDATE app.claims SET state = 'Approved', version = version + 1 WHERE id = '{id}'", "ZC003");
        await RefusedAsync(reviewer, insurer, $"UPDATE app.claims SET version = version + 2 WHERE id = '{id}'", "ZC003");
        await RefusedAsync(second, insurer, $"UPDATE app.claims SET assigned_to = '{reviewer}', version = version + 1 WHERE id = '{id}'", PostgresErrorCodes.InsufficientPrivilege);
        // Rewriting what was submitted, or the record of it.
        await RefusedAsync(clerk, clinic, $"DELETE FROM app.claim_lines WHERE revision_id IN (SELECT id FROM app.claim_revisions WHERE claim_id = '{id}')", "ZC003");
        await RefusedAsync(clerk, clinic, $"UPDATE app.claim_revisions SET total = 1 WHERE claim_id = '{id}'", "ZC003");
        await RefusedAsync(clerk, clinic, $"UPDATE app.claims SET insurer_id = '{clinic}' WHERE id = '{id}'", PostgresErrorCodes.InsufficientPrivilege);
        await RefusedAsync(clerk, clinic, $"DELETE FROM app.claim_events WHERE claim_id = '{id}'", PostgresErrorCodes.InsufficientPrivilege);
        await RefusedAsync(reviewer, insurer, "UPDATE app.claim_decisions SET allowed = 1", PostgresErrorCodes.InsufficientPrivilege);
        await RefusedAsync(reviewer, insurer, "DELETE FROM app.benefit_reservations", PostgresErrorCodes.InsufficientPrivilege);
        // A decision by someone who does not hold the claim, and by the clinic.
        var decision = $"INSERT INTO app.claim_decisions SELECT gen_random_uuid(), '{id}', r.id, 1, 'Denied', 'Other', 'x', 15000, 0, 0, 0, 'x', '{{0}}', now() FROM app.claim_revisions r WHERE r.claim_id = '{id}'";
        await RefusedAsync(second, insurer, string.Format(null, decision, second), PostgresErrorCodes.InsufficientPrivilege);
        await RefusedAsync(clerk, clinic, string.Format(null, decision, clerk), PostgresErrorCodes.InsufficientPrivilege);
        Assert.Equal("UnderReview", await ClaimDesk.StateAsync(desk.Reviewer, id));
    }

    private static async Task<Guid> UserIdAsync(SecureClient client)
    {
        var email = (await client.JsonAsync("/api/v1/me")).GetProperty("email").GetString()!;
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand("SELECT id FROM identity.users WHERE email = $1");
        command.Parameters.AddWithValue(email);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private static async Task RefusedAsync(Guid user, Guid organization, string sql, string expected)
    {
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var identity = new NpgsqlCommand($"SELECT set_config('app.user_id', '{user}', true), set_config('app.org_id', '{organization}', true)", connection);
        await identity.ExecuteNonQueryAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.True(expected == error.SqlState, $"{sql}\n{error.SqlState} {error.MessageText}");
    }
}

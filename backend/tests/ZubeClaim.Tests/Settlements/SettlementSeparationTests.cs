using System.Net;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Settlements;

public sealed class SettlementSeparationTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Other_insurers_clinics_and_roles_cannot_see_or_move_money()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var payment = await desk.PreparedAsync(claim);

        foreach (var step in new[] { "authorize", "check", "cancel", "reverse" })
        {
            await FinanceDesk.StepAsync(other.Second, payment, step, HttpStatusCode.NotFound);
            foreach (var client in new[] { desk.Claims.Reviewer, desk.Claims.Insurer.Admin, desk.Claims.Clerk })
            {
                await FinanceDesk.StepAsync(client, payment, step, HttpStatusCode.Forbidden);
            }
        }

        using (var foreign = await other.First.PostAsync("/api/v1/settlements", new { claimId = await desk.ApprovedAsync("100.00") }))
        {
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }

        await FinanceDesk.StepAsync(desk.Second, payment, "authorize");
        Assert.Equal(0, (await other.First.JsonAsync("/api/v1/settlements")).GetArrayLength());
        Assert.Equal(("0.00", "0.00", "0.00"), await other.LedgerAsync());
        Assert.Equal(0, (await other.ReconcileAsync()).GetProperty("differences").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, await desk.Claims.Clerk.StatusAsync("/api/v1/ledger"));
        Assert.Equal(HttpStatusCode.OK, await desk.Claims.Insurer.Admin.StatusAsync("/api/v1/ledger")); // may look, not touch
        Assert.Equal(0, (await other.Claims.Clerk.JsonAsync("/api/v1/claims")).GetArrayLength());
    }

    [Fact]
    public async Task Someone_who_reviewed_the_claim_cannot_pay_it_after_changing_role()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var reviewer = await UserIdAsync(desk.Claims.Reviewer);
        await ExecuteAsOwnerAsync($"UPDATE app.staff_memberships SET role = 'SettlementOfficer' WHERE user_id = '{reviewer}'");

        using var prepare = await desk.Claims.Reviewer.PostAsync("/api/v1/settlements", new { claimId = claim });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, prepare.StatusCode);
        await FinanceDesk.StepAsync(desk.Claims.Reviewer, await desk.PreparedAsync(claim), "authorize", HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Database_refuses_dishonest_bookkeeping()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var paidClaim = await desk.ApprovedAsync();
        var paid = await desk.PreparedAsync(paidClaim);
        await FinanceDesk.StepAsync(desk.Second, paid, "authorize");
        var openClaim = await desk.ApprovedAsync("1000.00");
        var open = await desk.PreparedAsync(openClaim);
        var approved = await desk.ApprovedAsync("2000.00");
        var insurer = desk.Claims.Insurer.Organization.Id;
        var (first, second) = (await UserIdAsync(desk.First), await UserIdAsync(desk.Second));
        const string denied = PostgresErrorCodes.InsufficientPrivilege;

        // Skipping authorization, authorizing your own payment, changing the amount, pretending it was paid.
        await RefusedAsync(second, insurer, "ZC003", $"UPDATE app.settlements SET state = 'Paid', reference = 'x', completed_at = now() WHERE id = '{open}'");
        await RefusedAsync(first, insurer, PostgresErrorCodes.CheckViolation, $"UPDATE app.settlements SET state = 'Sending', authorized_by = '{first}', authorized_at = now(), attempts = 1 WHERE id = '{open}'");
        await RefusedAsync(first, insurer, "ZC003", $"UPDATE app.settlements SET state = 'Sending', authorized_by = '{second}', authorized_at = now(), attempts = 1 WHERE id = '{open}'");
        await RefusedAsync(first, insurer, denied, $"UPDATE app.settlements SET amount = 1 WHERE id = '{open}'");
        await RefusedAsync(second, insurer, "ZC003", $"UPDATE app.claims SET state = 'Settled', version = version + 1 WHERE id = '{openClaim}'");
        // Paid without ledger entries, or with entries that do not balance: refused when the transaction ends.
        await RefusedAsync(second, insurer, "ZC004",
            $"UPDATE app.settlements SET state = 'Sending', authorized_by = '{second}', authorized_at = now(), attempts = 1 WHERE id = '{open}'",
            $"UPDATE app.settlements SET state = 'Paid', reference = 'x1', completed_at = now() WHERE id = '{open}'");
        await RefusedAsync(second, insurer, "ZC004",
            $"UPDATE app.settlements SET state = 'Sending', authorized_by = '{second}', authorized_at = now(), attempts = 1 WHERE id = '{open}'",
            $"UPDATE app.settlements SET state = 'Paid', reference = 'x2', completed_at = now() WHERE id = '{open}'",
            $"INSERT INTO app.ledger_entries VALUES (gen_random_uuid(), '{insurer}', '{open}', 'ClaimsCost', 900, now()), (gen_random_uuid(), '{insurer}', '{open}', 'SimulatedBank', -899, now())");
        await RefusedAsync(second, insurer, "ZC004", $"INSERT INTO app.ledger_entries VALUES (gen_random_uuid(), '{insurer}', '{open}', 'ClaimsCost', 900, now())");
        // A payment for more than the decision, or a second payment for the same decision.
        await RefusedAsync(first, insurer, denied, Prepare(approved, "d.insurer_pays + 1"));
        await RefusedAsync(first, insurer, denied, Prepare(paidClaim, "d.insurer_pays"));
        // Changing or removing what is already in the books.
        await RefusedAsync(second, insurer, denied, "UPDATE app.ledger_entries SET amount = 1");
        await RefusedAsync(second, insurer, denied, "DELETE FROM app.settlements");
        await RefusedAsync(second, insurer, denied, "DELETE FROM paysim.payments");
        // Even the account that owns the tables.
        foreach (var sql in new[] { $"DELETE FROM app.ledger_entries WHERE settlement_id = '{paid}'", $"UPDATE app.ledger_entries SET amount = 1 WHERE settlement_id = '{paid}'", $"DELETE FROM app.settlements WHERE id = '{open}'" })
        {
            Assert.Equal("ZC003", (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsOwnerAsync(sql))).SqlState);
        }

        Assert.Equal(("13500.00", "-13500.00", "0.00"), await desk.LedgerAsync());

        string Prepare(Guid claim, string amount) => $"""
            INSERT INTO app.settlements (id, insurer_id, provider_id, claim_id, decision_id, kind, amount, state, prepared_by, prepared_at, attempts)
            SELECT gen_random_uuid(), c.insurer_id, c.provider_id, c.id, d.id, 'Payment', {amount}, 'Prepared', '{first}', now(), 0
            FROM app.claims c JOIN app.claim_decisions d ON d.claim_id = c.id WHERE c.id = '{claim}'
            """;
    }

    private static async Task ExecuteAsOwnerAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<Guid> UserIdAsync(SecureClient client)
    {
        var email = (await client.JsonAsync("/api/v1/me")).GetProperty("email").GetString()!;
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand("SELECT id FROM identity.users WHERE email = $1");
        command.Parameters.AddWithValue(email);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private static async Task RefusedAsync(Guid user, Guid organization, string expected, params string[] statements)
    {
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var identity = new NpgsqlCommand($"SELECT set_config('app.user_id', '{user}', true), set_config('app.org_id', '{organization}', true)", connection);
        await identity.ExecuteNonQueryAsync(Cancel);
        var error = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            foreach (var sql in statements)
            {
                await using var command = new NpgsqlCommand(sql, connection);
                await command.ExecuteNonQueryAsync(Cancel);
            }

            await transaction.CommitAsync(Cancel); // balance is checked here
        });
        Assert.True(expected == error.SqlState, $"{statements[^1]}\n{error.SqlState} {error.MessageText}");
    }
}

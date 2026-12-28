using System.Net;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Coverage;

public sealed class CoverageSeparationTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task One_insurer_cannot_see_or_change_anothers_plans_contracts_or_members()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var victim = await Insurer.CreateAsync(factory);
        using var attacker = await Insurer.CreateAsync(factory);
        var draft = await victim.AddAsync($"/api/v1/plans/{victim.PlanId}/versions",
            new { startsOn = Insurer.Today.AddDays(200), endsOn = Insurer.Today.AddDays(300), annualLimit = "1" });
        var service = await victim.AddServiceAsync(draft, "CONSULT", "1.00", 0, 0, true);

        foreach (var path in new[] { "/api/v1/plans", "/api/v1/contracts", "/api/v1/enrollments", "/api/v1/insured-members" })
        {
            var text = (await attacker.Admin.JsonAsync(path)).ToString();
            foreach (var id in new[] { victim.PlanId, victim.VersionId, victim.ContractId, victim.EnrollmentId, victim.MemberId, victim.Clinic.Id })
            {
                Assert.DoesNotContain(id.ToString(), text, StringComparison.OrdinalIgnoreCase);
            }
        }

        var end = new { endsOn = Insurer.Today };
        var dates = new { startsOn = Insurer.Today, endsOn = Insurer.Today.AddDays(5), annualLimit = "1" };
        await attacker.ExpectAsync(HttpMethod.Post, $"/api/v1/plans/{victim.PlanId}/versions", dates, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{draft}/publish", new { }, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Delete, $"/api/v1/plan-versions/{draft}/services/{service}", new { }, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Patch, $"/api/v1/contracts/{victim.ContractId}", end, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Patch, $"/api/v1/enrollments/{victim.EnrollmentId}", end, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Post, "/api/v1/enrollments",
            new { memberId = victim.MemberId, planVersionId = attacker.VersionId, startsOn = Insurer.Today, endsOn = Insurer.Today }, HttpStatusCode.NotFound);
        await attacker.ExpectAsync(HttpMethod.Post, "/api/v1/enrollments",
            new { memberId = attacker.MemberId, planVersionId = victim.VersionId, startsOn = Insurer.Today, endsOn = Insurer.Today }, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Only_the_insurers_administrator_changes_coverage()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var world = new World(factory);
        var (reviewerClient, _, _) = await world.StaffAsync(insurer.Organization, StaffRole.ClaimsReviewer);
        var (platformClient, _, _) = await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator);
        using var reviewer = reviewerClient;
        using var platform = platformClient;

        Assert.Equal(HttpStatusCode.OK, await reviewer.StatusAsync("/api/v1/plans"));
        foreach (var client in new[] { reviewer, platform, insurer.Clerk })
        {
            using var plan = await client.PostAsync("/api/v1/plans", new { name = "Not allowed" });
            using var contract = await client.PostAsync("/api/v1/contracts", new { providerId = insurer.Clinic.Id, startsOn = Insurer.Today });
            Assert.Equal(HttpStatusCode.Forbidden, plan.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, contract.StatusCode);
        }

        foreach (var client in new[] { platform, insurer.Clerk })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync("/api/v1/plans"));
            Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync("/api/v1/enrollments"));
        }

        using var insurerAsking = await insurer.AskAsync(insurer.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, insurerAsking.StatusCode);
    }

    [Fact]
    public async Task Published_versions_and_overlapping_dates_are_refused_with_a_clear_answer()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var service = new { code = "NEW", description = "Fictional", isCovered = true, price = "1.00", memberPercent = 0, waitingDays = 0 };
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{insurer.VersionId}/services", service, HttpStatusCode.UnprocessableEntity);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{insurer.VersionId}/publish", new { }, HttpStatusCode.UnprocessableEntity);

        var overlapping = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions",
            new { startsOn = Insurer.Today.AddDays(150), endsOn = Insurer.Today.AddDays(400), annualLimit = "1" });
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{overlapping}/publish", new { }, HttpStatusCode.UnprocessableEntity); // no services
        await insurer.AddServiceAsync(overlapping, "CONSULT", "1.00", 0, 0, true);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{overlapping}/publish", new { }, HttpStatusCode.Conflict);
        await insurer.ExpectAsync(HttpMethod.Post, "/api/v1/contracts", new { providerId = insurer.Clinic.Id, startsOn = Insurer.Today }, HttpStatusCode.Conflict);
        await insurer.ExpectAsync(HttpMethod.Post, "/api/v1/enrollments",
            new { memberId = insurer.MemberId, planVersionId = insurer.VersionId, startsOn = insurer.EnrolledTo, endsOn = insurer.EnrolledTo.AddDays(3) }, HttpStatusCode.Conflict);
        await insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insured-members",
            new { memberNumber = insurer.MemberNumber, displayName = "Copy", dateOfBirth = insurer.BirthDate }, HttpStatusCode.Conflict);
        foreach (var bad in new[] { "12.345", "-1", "1e5", "1,000", "" })
        {
            await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plans/{insurer.PlanId}/versions",
                new { startsOn = Insurer.Today, endsOn = Insurer.Today, annualLimit = bad }, HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task Two_people_enrolling_the_same_member_at_once_cannot_both_succeed()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var body = new { memberId = insurer.MemberId, planVersionId = insurer.VersionId, startsOn = insurer.EnrolledTo.AddDays(1), endsOn = insurer.EnrolledTo.AddDays(10) };

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => insurer.Admin.PostAsync("/api/v1/enrollments", body)));

        Assert.Equal(1, answers.Count(a => a.StatusCode is HttpStatusCode.Created));
        Assert.Equal(4, answers.Count(a => a.StatusCode is HttpStatusCode.Conflict));
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Database_keeps_published_versions_final_even_for_the_account_that_owns_the_tables()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        await using var owner = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        foreach (var sql in new[]
        {
            $"UPDATE app.plan_versions SET ends_on = ends_on + 1 WHERE id = '{insurer.VersionId}'",
            $"UPDATE app.plan_versions SET status = 'Draft' WHERE id = '{insurer.VersionId}'",
            $"UPDATE app.plan_services SET price = 1 WHERE plan_version_id = '{insurer.VersionId}'",
            $"DELETE FROM app.plan_services WHERE plan_version_id = '{insurer.VersionId}'",
        })
        {
            await using var command = owner.CreateCommand(sql);
            var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
            Assert.Equal("ZC001", error.SqlState);
        }
    }

    [Fact]
    public async Task Clinic_cannot_list_members_or_prices_even_by_talking_to_the_database()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var clerk = (await insurer.Clerk.JsonAsync("/api/v1/me")).GetProperty("email").GetString();
        await using var setup = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var find = setup.CreateCommand("SELECT id FROM identity.users WHERE email = $1");
        find.Parameters.AddWithValue(clerk!);
        var clerkId = (Guid)(await find.ExecuteScalarAsync(Cancel))!;

        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await RunAsync($"SELECT set_config('app.user_id', '{clerkId}', true), set_config('app.org_id', '{insurer.Clinic.Id}', true)");
        foreach (var table in new[] { "insured_members", "enrollments", "plans", "plan_versions", "plan_services" })
        {
            Assert.Equal(0L, await RunAsync($"SELECT count(*) FROM app.{table}"));
        }

        Assert.Equal(1L, await RunAsync("SELECT count(*) FROM app.provider_contracts"));
        Assert.Equal(0L, await RunAsync("SELECT count(*) FROM app.provider_directory()"));
        var facts = $"SELECT count(*) FROM app.coverage_facts('{insurer.Organization.Id}', '{insurer.MemberNumber}', '{{0}}', current_date, 'CONSULT')";
        Assert.Equal(1L, await RunAsync(string.Format(null, facts, insurer.BirthDate.ToString("yyyy-MM-dd", null))));
        Assert.Equal(0L, await RunAsync(string.Format(null, facts, "1999-01-01")));

        async Task<object?> RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return await command.ExecuteScalarAsync(Cancel);
        }
    }
}

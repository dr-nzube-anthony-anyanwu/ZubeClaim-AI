using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Coverage.BenefitLimitTests;

namespace ZubeClaim.Tests.Coverage;

/// <summary>All benefits of one confirmed person before care (ADR-034).</summary>
public sealed class BenefitOverviewTests
{
    private const string Path = "/api/v1/eligibility/benefits";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = Insurer.Today;

    [Fact]
    public async Task Clinic_sees_all_benefits_of_one_person_and_the_rest_changes_after_a_decision()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);

        var before = await OverviewAsync(clinic, desk);
        Assert.Equal(("Covered", "ZC-Fictional Gold", "500000.00", "500000.00"), (Text(before, "outcome"), Text(before, "planName"), Text(before, "yearlyLimit"), Text(before, "yearlyLeft")));
        Assert.Equal(["CONSULT", "COSMETIC", "FIELDS", "FRAME", "LENS", "OCT", "SURGERY"], before.GetProperty("services").EnumerateArray().Select(s => Text(s, "code")!).Order(StringComparer.Ordinal));
        var frame = Service(before, "FRAME");
        Assert.Equal(("Covered", "5000.00", "50000.00", 1, "50000.00", "No sunglasses"), (Text(frame, "outcome"), Text(frame, "memberShare"), Text(frame, "priceLimit"),
            frame.GetProperty("benefit").GetProperty("unitsLeft").GetInt32(), Text(frame.GetProperty("benefit"), "amountLeft"), Text(frame, "exclusions")));
        Assert.Equal(("ServiceNotCovered", JsonValueKind.Null), (Text(Service(before, "COSMETIC"), "reason"), Service(before, "COSMETIC").GetProperty("priceLimit").ValueKind));
        Assert.Equal("WaitingPeriod", Text(Service(before, "SURGERY"), "reason"));

        // A claim can start from the overview.
        using var started = await desk.CreateAsync(before.GetProperty("checkId").GetGuid(), Guid.NewGuid(), clinic);
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);

        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("FRAME", 1, "50000.00")), HttpStatusCode.NoContent, "50000.00");
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("OCT", 1, "35000.00")), HttpStatusCode.NoContent, "35000.00");
        var after = await OverviewAsync(clinic, desk);
        Assert.Equal(("423500.00", "BenefitUsedUp", "15000.00", true), (Text(after, "yearlyLeft"), Text(Service(after, "FRAME"), "reason"),
            Text(Service(after, "OCT").GetProperty("benefit"), "amountLeft"), Service(after, "OCT").GetProperty("isPartlyUsed").GetBoolean()));
    }

    [Fact]
    public async Task Answer_holds_only_these_fields_and_no_history()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today.AddDays(-40), ("FRAME", 1, "50000.00")), HttpStatusCode.NoContent, "50000.00");

        var answer = await OverviewAsync(clinic, desk);

        Assert.Equal(["checkId", "currency", "outcome", "planName", "reason", "services", "validUntil", "yearlyLeft", "yearlyLimit"], Names(answer));
        Assert.Equal(["asksEye", "benefit", "category", "code", "description", "exclusions", "isPartlyUsed", "memberFixed", "memberPercent", "memberShare", "needsAuthorization", "outcome", "part", "priceLimit", "reason"], Names(Service(answer, "FRAME")));
        Assert.Equal(["amountLeft", "framesLeft", "larger", "lensesLeft", "name", "unitsLeft"], Names(Service(answer, "FRAME").GetProperty("benefit")));
        foreach (var hidden in new[] { Today.AddDays(-40), Today.AddDays(-40).AddMonths(24) })
        {
            Assert.DoesNotContain($"{hidden:yyyy-MM-dd}", answer.GetRawText(), StringComparison.Ordinal); // neither the visit nor the day it is free again
        }

        Assert.DoesNotContain("Fictional Member", answer.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(desk.Insurer.MemberNumber, factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("FRAME", factory.Logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Overview_single_check_and_claim_decision_agree_for_every_service()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("OCT", 1, "35000.00")), HttpStatusCode.NoContent, "35000.00");
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("FRAME", 1, "50000.00")), HttpStatusCode.NoContent, "50000.00");

        foreach (var service in (await OverviewAsync(clinic, desk)).GetProperty("services").EnumerateArray())
        {
            var single = await desk.Insurer.AnswerAsync(service: Text(service, "code")!);
            foreach (var field in new[] { "outcome", "reason", "memberShare", "isPartlyUsed" })
            {
                Assert.Equal(single.GetProperty(field).ToString(), service.GetProperty(field).ToString());
            }

            var claim = await UnderReviewAsync(desk, Today, (Text(service, "code")!, 1, "900000.00"));
            var line = (await desk.Reviewer.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("revisions")[0].GetProperty("lines")[0];
            Assert.Equal(Text(service, "reason"), Text(line, "finding"));
            var most = decimal.Parse(Text(line, "most")!, System.Globalization.CultureInfo.InvariantCulture);
            var limit = Text(service, "priceLimit") is { } price ? decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) : 0m;
            Assert.True(Text(service, "outcome") is "Covered" ? service.GetProperty("isPartlyUsed").GetBoolean() ? most > 0 && most < limit : most == limit : most == 0, $"{service} {line}");
        }
    }

    [Fact]
    public async Task Used_up_yearly_limit_is_said_before_care_and_a_waiting_decision_stays_secret()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, insurer => insurer.AddServiceAsync(insurer.VersionId, "LARGE", "490000.00", 0, 0, true));
        using var clinic = await ClinicAdminAsync(factory, desk);
        var id = await UnderReviewAsync(desk, Today, ("LARGE", 1, "490000.00"));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "490000.00"); // above the limit for one reviewer, so it waits
        var waiting = await OverviewAsync(clinic, desk);
        Assert.Equal(("500000.00", "1500.00"), (Text(waiting, "yearlyLeft"), Text(Service(waiting, "CONSULT"), "memberShare")));

        await ClaimDesk.ExpectAsync(desk.SecondReviewer, $"{id}/confirm", new { version = await ClaimDesk.VersionAsync(desk.SecondReviewer, id), agreed = true, note = (string?)null });
        var little = await OverviewAsync(clinic, desk);
        Assert.Equal(("10000.00", true), (Text(little, "yearlyLeft"), Service(little, "CONSULT").GetProperty("isPartlyUsed").GetBoolean())); // 13,500 is needed
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("LARGE", 1, "10000.00")), HttpStatusCode.NoContent, "10000.00");
        var none = await OverviewAsync(clinic, desk);
        Assert.Equal(("0.00", "NotCovered", "YearlyLimitUsedUp"), (Text(none, "yearlyLeft"), Text(Service(none, "CONSULT"), "outcome"), Text(Service(none, "CONSULT"), "reason")));
        Assert.Equal("YearlyLimitUsedUp", Text(await desk.Insurer.AnswerAsync(), "reason")); // the single check says it too
    }

    [Fact]
    public async Task Wrong_people_and_wrong_details_learn_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);
        var world = new World(factory);
        using var anonymous = new SecureClient(factory);
        using var stranger = (await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderAdmin)).Client;

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(anonymous, desk));
        using var front = (await world.StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk)).Client;
        using var billing = (await world.StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing)).Client;
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(front, desk)); // clinic staff without two-step sign-in
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(billing, desk)); // two steps, but not this duty
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(desk.Reviewer, desk));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(desk.Insurer.Admin, desk));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(stranger, desk)); // no contract

        var wrongDate = await OverviewAsync(clinic, desk, born: desk.Insurer.BirthDate.AddDays(1));
        var wrongNumber = await OverviewAsync(clinic, desk, number: "SYN-NOBODY");
        foreach (var answer in new[] { wrongDate, wrongNumber })
        {
            Assert.Equal(("Unknown", "NotConfirmed", 0, JsonValueKind.Null, JsonValueKind.Null), (Text(answer, "outcome"), Text(answer, "reason"),
                answer.GetProperty("services").GetArrayLength(), answer.GetProperty("planName").ValueKind, answer.GetProperty("yearlyLeft").ValueKind));
        }

        var before = await OverviewAsync(clinic, desk, date: desk.Insurer.EnrolledFrom.AddDays(-1));
        Assert.Equal(("NotCovered", "NotEnrolledOnDate", 0, JsonValueKind.Null), (Text(before, "outcome"), Text(before, "reason"), before.GetProperty("services").GetArrayLength(), before.GetProperty("yearlyLimit").ValueKind));

        await using var closed = new ApiFactory { RealDatabase = true, OverviewOpen = false };
        using var other = await ClinicAdminAsync(closed, desk);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await StatusAsync(other, desk));
    }

    [Fact]
    public async Task Guessing_and_mass_lookups_are_stopped()
    {
        await using var factory = new ApiFactory { RealDatabase = true, OverviewsPerHour = 3 };
        using var desk = await EyeDeskAsync(factory);
        var clients = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ClinicAdminAsync(factory, desk)));
        var results = await Task.WhenAll(clients.Select(c => StatusAsync(c, desk)));
        Assert.Equal((3, 3), (results.Count(r => r is HttpStatusCode.OK), results.Count(r => r is HttpStatusCode.TooManyRequests)));
        Assert.Equal("Covered", Text(await desk.Insurer.AnswerAsync(), "outcome")); // the simple check still works

        // Failed attempts of both kinds count together.
        await using var open = new ApiFactory { RealDatabase = true };
        using var second = await EyeDeskAsync(open);
        using var clinic = await ClinicAdminAsync(open, second);
        for (var i = 0; i < 5; i++)
        {
            await OverviewAsync(clinic, second, number: $"SYN-GUESS-{i}");
            await second.Insurer.AnswerAsync(number: $"SYN-GUESS-{i}");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(clinic, second));
        foreach (var client in clients)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task Database_answers_only_for_a_recorded_question_of_the_same_person_and_clinic()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);
        var me = await MemberPortalTests.UserIdAsync(clinic);
        var clerk = await MemberPortalTests.UserIdAsync(desk.Clerk);
        var reviewer = await MemberPortalTests.UserIdAsync(desk.Reviewer);
        var provider = desk.Insurer.Clinic.Id;
        var check = (await OverviewAsync(clinic, desk)).GetProperty("checkId").GetGuid();
        var single = (await desk.Insurer.AnswerAsync()).GetProperty("checkId").GetGuid();
        static string Ask(Guid id) => $"SELECT count(*) FROM app.overview_services('{id}')";

        Assert.Equal(7L, await MemberPortalTests.AskAsync(me, provider, Ask(check)));
        Assert.Equal(0L, await MemberPortalTests.AskAsync(clerk, provider, Ask(check))); // a colleague asks for themselves
        Assert.Equal(0L, await MemberPortalTests.AskAsync(clerk, provider, Ask(single))); // one service is not all services
        Assert.Equal(0L, await MemberPortalTests.AskAsync(me, provider, Ask(Guid.NewGuid())));
        Assert.Equal(0L, await MemberPortalTests.AskAsync(reviewer, desk.Insurer.Organization.Id, Ask(check)));
        await OwnerAsync($"UPDATE app.eligibility_checks SET expires_at = now() - interval '1 minute' WHERE id = '{check}'");
        Assert.Equal(0L, await MemberPortalTests.AskAsync(me, provider, Ask(check)));
        var fresh = (await OverviewAsync(clinic, desk)).GetProperty("checkId").GetGuid();
        await desk.Insurer.ExpectAsync(HttpMethod.Patch, $"/api/v1/contracts/{desk.Insurer.ContractId}", new { endsOn = Today.AddDays(-1) }, HttpStatusCode.NoContent);
        Assert.Equal(0L, await MemberPortalTests.AskAsync(me, provider, Ask(fresh))); // the contract has ended

        foreach (var sql in new[] { "SELECT * FROM app.plan_services", "SELECT * FROM app.plan_benefits", "SELECT * FROM app.benefit_uses", "SELECT * FROM app.my_benefits()", "SELECT * FROM app.my_cover_checks()" })
        {
            Assert.Null(await MemberPortalTests.AskAsync(me, provider, sql));
        }

        await MemberPortalTests.RefusedAsync(me, provider, PostgresErrorCodes.InsufficientPrivilege, $"SELECT app.yearly_left('{me}', '{me}', false)");
    }

    [Fact]
    public async Task Member_sees_the_rest_the_day_it_is_free_again_and_who_asked()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        using var clinic = await ClinicAdminAsync(factory, desk);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today.AddDays(-40), ("FRAME", 1, "50000.00")), HttpStatusCode.NoContent, "50000.00");
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today.AddDays(-30), ("LENS", 1, "20000.00")), HttpStatusCode.NoContent, "20000.00");
        await OverviewAsync(clinic, desk);
        await OverviewAsync(clinic, desk, born: desk.Insurer.BirthDate.AddDays(1)); // not confirmed, so it is nobody's

        var benefits = (await member.JsonAsync("/api/v1/my/coverage"))[0].GetProperty("benefits").EnumerateArray().ToDictionary(b => Text(b, "name")!);
        Assert.Equal((0, "5000.00", $"{Today.AddDays(-40).AddMonths(24):yyyy-MM-dd}"), (benefits["Frames"].GetProperty("unitsLeft").GetInt32(), Text(benefits["Frames"], "amountLeft"), Text(benefits["Frames"], "freeAgainOn")));
        Assert.Equal((1, JsonValueKind.Null), (benefits["Lenses"].GetProperty("unitsLeft").GetInt32(), benefits["Lenses"].GetProperty("freeAgainOn").ValueKind));
        Assert.Equal(("46500.00", JsonValueKind.Null), (Text(benefits["Investigations"], "amountLeft"), benefits["Investigations"].GetProperty("unitsLeft").ValueKind));

        var checks = (await member.JsonAsync("/api/v1/my/cover-checks")).EnumerateArray().ToList();
        Assert.Equal((3, true, desk.Insurer.Clinic.DisplayName), (checks.Count, checks[0].GetProperty("allBenefits").GetBoolean(), Text(checks[0], "clinic")));
        Assert.Equal(["allBenefits", "at", "clinic", "insurer"], Names(checks[0])); // no staff name
        await OwnerAsync($"UPDATE app.eligibility_checks SET checked_at = now() - interval '13 months' WHERE insurer_id = '{desk.Insurer.Organization.Id}'");
        Assert.Equal(0, (await member.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength());

        // Another member of the same insurer sees none of it.
        var otherId = await desk.Insurer.AddAsync("/api/v1/insured-members", new { memberNumber = $"SYN-{Guid.NewGuid().ToString("N")[..12]}", displayName = "Fictional Other", dateOfBirth = "1991-01-01" });
        using var other = await MemberDesk.JoinAsync(factory, desk.Insurer, otherId);
        Assert.Equal((0, 0), ((await other.JsonAsync("/api/v1/my/coverage")).GetArrayLength(), (await other.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength()));
        Assert.Equal(0, (await clinic.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength()); // staff see only what is about themselves
    }

    [Theory]
    [InlineData(null, "1500", false, CoverageReason.None)]
    [InlineData("13500", "1500", false, CoverageReason.None)]
    [InlineData("13499.99", null, true, CoverageReason.None)]
    [InlineData("0", null, false, CoverageReason.YearlyLimitUsedUp)]
    public void Yearly_limit_belongs_to_the_answer(string? left, string? share, bool partly, CoverageReason reason)
    {
        var year = new DatePeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        static decimal? Read(string? text) => text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var answer = CoverageEvaluator.Evaluate(new CoverageFacts(year, new EnrollmentFacts(year, year.StartsOn, year),
            new ServiceFacts(true, 15_000m, new MemberShare(10m), 0), Read(left)), new DateOnly(2026, 6, 1));
        Assert.Equal((Read(share), partly, reason), (answer.MemberShare, answer.IsPartlyUsed, answer.Reason));
    }

    /// <summary>Clinic staff who signed in with two steps.</summary>
    private static async Task<SecureClient> ClinicAdminAsync(ApiFactory factory, ClaimDesk desk) =>
        (await new World(factory).StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderAdmin)).Client;

    private static Task<HttpResponseMessage> AskAsync(SecureClient client, ClaimDesk desk, DateOnly? born = null, string? number = null, DateOnly? date = null) =>
        client.PostAsync(Path, new { insurerId = desk.Insurer.Organization.Id, memberNumber = number ?? desk.Insurer.MemberNumber, dateOfBirth = born ?? desk.Insurer.BirthDate, serviceDate = date ?? Today });

    private static async Task<HttpStatusCode> StatusAsync(SecureClient client, ClaimDesk desk)
    {
        using var response = await AskAsync(client, desk);
        return response.StatusCode;
    }

    private static async Task<JsonElement> OverviewAsync(SecureClient client, ClaimDesk desk, DateOnly? born = null, string? number = null, DateOnly? date = null)
    {
        using var response = await AskAsync(client, desk, born, number, date);
        Assert.True(response.StatusCode is HttpStatusCode.OK, $"{response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static JsonElement Service(JsonElement overview, string code) => overview.GetProperty("services").EnumerateArray().Single(s => Text(s, "code") == code);
    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();
    private static IEnumerable<string> Names(JsonElement element) => element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);

    private static async Task OwnerAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}

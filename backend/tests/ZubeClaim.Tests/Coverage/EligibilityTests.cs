using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Coverage;

public sealed class EligibilityTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Clinic_gets_the_right_answer_and_nothing_more()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);

        var covered = await insurer.AnswerAsync();
        Assert.Equal("Covered", Text(covered, "outcome"));
        Assert.Equal("1500.00", Text(covered, "memberShare"));
        Assert.Equal("ZC-Fictional Gold", Text(covered, "planName"));
        Assert.Equal(["checkId", "currency", "isPartlyUsed", "memberShare", "needsAuthorization", "outcome", "planName", "reason", "validUntil"],
            covered.EnumerateObject().Select(p => p.Name).Order());
        var validFor = covered.GetProperty("validUntil").GetDateTimeOffset() - DateTimeOffset.UtcNow;
        Assert.InRange(validFor, TimeSpan.FromHours(23.9), TimeSpan.FromHours(24.1));

        foreach (var (date, service, outcome, reason) in new[]
        {
            (insurer.EnrolledFrom.AddDays(-1), "CONSULT", "NotCovered", "NotEnrolledOnDate"),
            (insurer.EnrolledFrom, "CONSULT", "Covered", "None"),
            (insurer.EnrolledTo, "CONSULT", "Covered", "None"),
            (insurer.EnrolledTo.AddDays(1), "CONSULT", "NotCovered", "NotEnrolledOnDate"),
            (Insurer.Today.AddDays(-151), "CONSULT", "NotCovered", "NoContractOnDate"),
            (insurer.EnrolledFrom.AddDays(119), "SURGERY", "NotCovered", "WaitingPeriod"),
            (insurer.EnrolledFrom.AddDays(120), "SURGERY", "Covered", "None"),
            (Insurer.Today, "COSMETIC", "NotCovered", "ServiceNotCovered"),
            (Insurer.Today, "NOT-LISTED", "Unknown", "ServiceNotListed"),
        })
        {
            var answer = await insurer.AnswerAsync(date, service);
            Assert.Equal((outcome, reason), (Text(answer, "outcome"), Text(answer, "reason")));
        }
    }

    [Fact]
    public async Task Wrong_number_and_wrong_birth_date_look_the_same_and_guessing_is_stopped()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);

        var wrongNumber = await insurer.AnswerAsync(number: "SYN-NOBODY");
        var wrongBirthDate = await insurer.AnswerAsync(born: insurer.BirthDate.AddDays(1));
        foreach (var field in new[] { "outcome", "reason", "planName", "memberShare" })
        {
            Assert.Equal(wrongNumber.GetProperty(field).ToString(), wrongBirthDate.GetProperty(field).ToString());
        }

        Assert.Equal(("Unknown", "NotConfirmed"), (Text(wrongNumber, "outcome"), Text(wrongNumber, "reason")));

        // Twelve guesses at the same moment: only eight more may be answered.
        var guesses = await Task.WhenAll(Enumerable.Range(2, 12).Select(day =>
            insurer.AskAsync(insurer.Clerk, born: insurer.BirthDate.AddDays(day))));
        Assert.Equal(EligibilityService.UnconfirmedLimit - 2, guesses.Count(g => g.StatusCode is HttpStatusCode.OK));
        Assert.Equal(4, guesses.Count(g => g.StatusCode is HttpStatusCode.TooManyRequests));

        // Even the right details are refused now, so a lucky guess is worthless.
        using var right = await insurer.AskAsync(insurer.Clerk);
        Assert.Equal(HttpStatusCode.TooManyRequests, right.StatusCode);
        Assert.DoesNotContain(insurer.MemberNumber, factory.Logs.AllText, StringComparison.OrdinalIgnoreCase);
        foreach (var guess in guesses)
        {
            guess.Dispose();
        }
    }

    [Fact]
    public async Task Without_a_contract_a_clinic_learns_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var (outsider, _, _) = await new World(factory).StaffAsync(
            await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderClerk);
        using var stranger = outsider;

        using var refused = await insurer.AskAsync(stranger);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.Equal(0, (await stranger.JsonAsync("/api/v1/eligibility/insurers")).GetArrayLength());
        Assert.Equal(insurer.Organization.Id,
            Assert.Single((await insurer.Clerk.JsonAsync("/api/v1/eligibility/insurers")).EnumerateArray()).GetProperty("id").GetGuid());

        // Ending the contract yesterday closes the door today, even for questions about last week.
        await insurer.ExpectAsync(HttpMethod.Patch, $"/api/v1/contracts/{insurer.ContractId}",
            new { endsOn = Insurer.Today.AddDays(-1) }, HttpStatusCode.NoContent);
        using var ended = await insurer.AskAsync(insurer.Clerk, Insurer.Today.AddDays(-7));
        Assert.Equal(HttpStatusCode.NotFound, ended.StatusCode);
    }

    [Fact]
    public async Task Renewal_does_not_restart_the_waiting_period_but_a_gap_does()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var split = insurer.EnrolledFrom.AddDays(90);
        await insurer.ExpectAsync(HttpMethod.Patch, $"/api/v1/enrollments/{insurer.EnrollmentId}", new { endsOn = split.AddDays(-1) }, HttpStatusCode.NoContent);
        var renewed = await insurer.AddAsync("/api/v1/enrollments",
            new { memberId = insurer.MemberId, planVersionId = insurer.VersionId, startsOn = split, endsOn = insurer.EnrolledTo.AddDays(60) });

        Assert.Equal("Covered", Text(await insurer.AnswerAsync(insurer.EnrolledFrom.AddDays(130), "SURGERY"), "outcome"));

        var number = insurer.MemberNumber + "-B";
        var second = await insurer.AddAsync("/api/v1/insured-members", new { memberNumber = number, displayName = "Fictional Second", dateOfBirth = insurer.BirthDate });
        await insurer.AddAsync("/api/v1/enrollments", new { memberId = second, planVersionId = insurer.VersionId, startsOn = insurer.EnrolledFrom, endsOn = split.AddDays(-2) });
        await insurer.AddAsync("/api/v1/enrollments", new { memberId = second, planVersionId = insurer.VersionId, startsOn = split, endsOn = insurer.EnrolledTo.AddDays(60) });
        Assert.Equal("WaitingPeriod", Text(await insurer.AnswerAsync(insurer.EnrolledFrom.AddDays(130), "SURGERY", number), "reason"));
        Assert.NotEqual(Guid.Empty, renewed);
    }

    [Fact]
    public async Task Each_answer_is_recorded_without_personal_details()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var id = (await insurer.AnswerAsync()).GetProperty("checkId").GetGuid();

        await using var database = World.SetupDatabase();
        var check = await database.EligibilityChecks.AsNoTracking().SingleAsync(c => c.Id == id, Cancel);
        Assert.Equal((insurer.Clinic.Id, insurer.EnrollmentId, 1500.00m, "2026.4"),
            (check.ProviderId, check.EnrollmentId!.Value, check.MemberShare!.Value, check.RuleVersion));
        Assert.True(await database.AuditEvents.AnyAsync(a => a.SubjectId == id && a.Action == "eligibility.checked", Cancel));
    }

    private static string? Text(JsonElement json, string name) => json.GetProperty(name).GetString();
}

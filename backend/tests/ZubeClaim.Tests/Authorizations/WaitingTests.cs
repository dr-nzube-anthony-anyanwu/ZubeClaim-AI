using System.Net;
using System.Text.Json;
using ZubeClaim.Application.Claims;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.AuthorizationDesk;
using W = ZubeClaim.Tests.Support.WaitingDesk;

namespace ZubeClaim.Tests.Authorizations;

/// <summary>Waiting for an insurer (ADR-042, TR-92 to TR-94, TR-109 and TR-110). Silence never approves anything.</summary>
public sealed class WaitingTests
{
    private static DateOnly Today => Insurer.Today;

    private static TreatmentAuthorization Ask(DateOnly? treatment = null, string? late = null) => TreatmentAuthorization.Request(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), treatment ?? Today, "A fictional reason.", late, 30, Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Insurers_promise_one_to_24_hours_and_two_to_30_days()
    {
        Assert.Equal((1, 24, 2, 30), (AnswerTime.RequireHours(1), AnswerTime.RequireHours(24), AnswerTime.RequireLateDays(2), AnswerTime.RequireLateDays(30)));
        Assert.Equal((1, 14), (AnswerTime.DefaultHours, AnswerTime.DefaultLateDays));
        foreach (var hours in new[] { 0, 25, -1 })
        {
            Assert.Throws<DomainRuleException>(() => AnswerTime.RequireHours(hours));
        }

        Assert.Throws<DomainRuleException>(() => AnswerTime.RequireLateDays(1));
        Assert.Throws<DomainRuleException>(() => AnswerTime.RequireLateDays(31));
    }

    [Fact]
    public void Treatment_is_noted_for_urgent_care_at_any_time_and_for_silence_only_when_the_time_is_over()
    {
        var (me, now) = (Guid.NewGuid(), DateTimeOffset.UtcNow);
        _ = TreatmentNote.Create(Ask(), TreatedReason.Urgent, Today, false, me, now);
        var note = TreatmentNote.Create(Ask(), TreatedReason.NoAnswer, Today, true, me, now);
        Assert.Throws<DomainRuleException>(() => TreatmentNote.Create(Ask(), TreatedReason.NoAnswer, Today, false, me, now));
        Assert.Throws<DomainRuleException>(() => TreatmentNote.Create(Ask(), TreatedReason.Urgent, Today.AddDays(1), false, me, now));
        Assert.Throws<DomainRuleException>(() => TreatmentNote.Create(Ask(), TreatedReason.Urgent, Today.AddDays(-1), false, me, now));
        Assert.Throws<DomainRuleException>(() => TreatmentNote.Create(Ask(Today.AddDays(-2), "It was an emergency."), TreatedReason.Urgent, Today, true, me, now));
        var ended = Ask();
        ended.MoveTo(AuthorizationState.Cancelled, ClaimParty.Provider);
        Assert.Throws<ClaimConflictException>(() => TreatmentNote.Create(ended, TreatedReason.Urgent, Today, true, me, now));
        note.Revoke(me, now);
        Assert.Throws<ClaimConflictException>(() => note.Revoke(me, now));
    }

    [Fact]
    public async Task Clock_runs_for_the_insurer_rests_for_the_clinic_and_both_sides_see_the_same()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await RequestedAsync(desk);
        var fresh = await W.ClockAsync(desk.Clerk, id);
        Assert.Equal((1, false, 0, false), (fresh.GetProperty("hours").GetInt32(), fresh.GetProperty("isOver").GetBoolean(), fresh.GetProperty("pauses").GetInt32(), fresh.GetProperty("isAnswered").GetBoolean()));
        Assert.InRange((fresh.GetProperty("dueAt").GetDateTimeOffset() - DateTimeOffset.UtcNow).TotalMinutes, 55, 65);

        // Forty minutes pass, then the insurer asks. The clock rests, also for hours.
        await StepAsync(desk.Reviewer, id, "take");
        await W.PassAsync(id, 40);
        await StepAsync(desk.Reviewer, id, "ask");
        await W.PassAsync(id, 300);
        var paused = await W.ClockAsync(desk.Clerk, id);
        Assert.Equal((JsonValueKind.Null, false, 1), (paused.GetProperty("dueAt").ValueKind, paused.GetProperty("isOver").GetBoolean(), paused.GetProperty("pauses").GetInt32()));
        Assert.InRange(paused.GetProperty("remainingMinutes").GetInt32(), 15, 21);

        // The answer does not give the insurer a new hour.
        await StepAsync(desk.Clerk, id, "answer");
        Assert.InRange(((await W.ClockAsync(desk.Reviewer, id)).GetProperty("dueAt").GetDateTimeOffset() - DateTimeOffset.UtcNow).TotalMinutes, 14, 21);
        await W.PassAsync(id, 25);
        Assert.Equal((await W.ClockAsync(desk.Clerk, id)).GetRawText(), (await W.ClockAsync(desk.Reviewer, id)).GetRawText());
        Assert.True((await W.ClockAsync(desk.Clerk, id)).GetProperty("isOver").GetBoolean());

        // The insurer sees it above everything newer. The clinic keeps the newest on top.
        var newer = await RequestedAsync(desk);
        async Task<List<Guid>> OrderAsync(SecureClient who) => [.. (await who.JsonAsync(Root)).EnumerateArray().Select(a => a.GetProperty("id").GetGuid())];
        Assert.Equal([id, newer], await OrderAsync(desk.Reviewer));
        Assert.Equal([newer, id], await OrderAsync(desk.Clerk));
        await StepAsync(desk.Clerk, newer, "cancel");

        // Everybody learns it where they work.
        Assert.Equal((1, 1), (Count(await desk.Clerk.JsonAsync("/api/v1/dashboard"), "NoAnswerInTime"), Count(await desk.Reviewer.JsonAsync("/api/v1/dashboard"), "OverdueRequests")));
        var work = (await desk.Clerk.JsonAsync("/api/v1/work"))[0];
        Assert.Equal((id, "NoAnswerInTime"), (work.GetProperty("id").GetGuid(), work.GetProperty("next").GetString()));
        var seen = (await member.JsonAsync("/api/v1/my/authorizations")).EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == id);
        Assert.True(seen.GetProperty("isOver").GetBoolean());
        Assert.DoesNotContain("clock", seen.GetRawText(), StringComparison.OrdinalIgnoreCase);

        // Too late is still an answer, and it counts as late.
        await StepAsync(desk.Reviewer, id, "take");
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "20000.00");
        Assert.Equal((true, true), ((await W.ClockAsync(desk.Clerk, id)).GetProperty("isOver").GetBoolean(), (await W.ClockAsync(desk.Clerk, id)).GetProperty("isAnswered").GetBoolean()));
        Assert.Equal(0, Count(await desk.Insurer.Admin.JsonAsync("/api/v1/dashboard"), "AnsweredInTime"));
        await ApprovedAsync(desk);
        Assert.Equal(50, Count(await desk.Insurer.Admin.JsonAsync("/api/v1/dashboard"), "AnsweredInTime"));
    }

    [Fact]
    public async Task Clock_never_runs_backwards_and_older_requests_have_none()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var id = await TakenAsync(desk);
        // As if the computer's clock had jumped back by ten minutes between the two steps.
        await OwnerAsync($"UPDATE app.authorization_events SET at = at - interval '10 minutes' WHERE authorization_id = '{id}' AND \"to\" = 'UnderReview'");
        Assert.InRange(((await W.ClockAsync(desk.Clerk, id)).GetProperty("dueAt").GetDateTimeOffset() - DateTimeOffset.UtcNow).TotalMinutes, 44, 56); // fifty left: ten were used, and nothing is given back
        await W.PassAsync(id, -120); // everything in the future
        Assert.False((await W.ClockAsync(desk.Clerk, id)).GetProperty("isOver").GetBoolean());

        await OwnerAsync($"UPDATE app.authorizations SET answer_hours = NULL, version = version WHERE false; ALTER TABLE app.authorizations DISABLE TRIGGER guard_step; UPDATE app.authorizations SET answer_hours = NULL WHERE id = '{id}'; ALTER TABLE app.authorizations ENABLE TRIGGER guard_step");
        Assert.Equal(JsonValueKind.Null, (await W.ClockAsync(desk.Clerk, id)).ValueKind);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await W.TreatedAsync(desk.Clerk, id, "NoAnswer")); // no promise, so no broken one
        Assert.Equal(HttpStatusCode.NoContent, await W.TreatedAsync(desk.Clerk, id));
    }

    [Fact]
    public async Task Nothing_the_clinic_reads_changes_while_a_second_reviewer_is_asked()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await TakenAsync(desk, Today.AddDays(5), ("LASER", 1, "300000.00"));
        async Task<string> Raw() => await PublicViewAsync(desk, member, id) + (await desk.Clerk.JsonAsync("/api/v1/work")).GetRawText() + (await desk.Clerk.JsonAsync(Root)).GetRawText();
        var before = await Raw();
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "300000.00");
        Assert.Equal("AwaitingSecondApproval", await StateAsync(desk.Reviewer, id));
        Assert.Equal(before, await Raw());

        // Everything the clinic could do before works in the same way, so trying tells it nothing either.
        Assert.Equal(HttpStatusCode.Created, (await W.UploadAsync(desk.Clerk, id)).Status);
        await W.PassAsync(id, 90);
        Assert.Equal(HttpStatusCode.NoContent, await W.TreatedAsync(desk.Clerk, id, "NoAnswer"));
        var note = (await ReadAsync(desk.Clerk, id)).GetProperty("treated")[0].GetProperty("id").GetGuid();
        using (var revoked = await desk.Clerk.PostAsync($"{Root}/{id}/treated/{note}/revoke"))
        {
            Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        }

        await StepAsync(desk.SecondReviewer, id, "confirm");
        Assert.Equal("Approved", await StateAsync(desk.Clerk, id));

        // Asking a second reviewer to withdraw is just as secret.
        before = await Raw();
        Assert.Equal((HttpStatusCode.OK, false), await W.WithdrawAsync(desk.Reviewer, id));
        Assert.Equal(before, await Raw());
    }

    [Fact]
    public async Task Treated_without_an_answer_pays_nothing_until_the_insurer_says_yes()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var id = await TakenAsync(desk);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await W.TreatedAsync(desk.Clerk, id, "NoAnswer")); // the hour is not over
        await W.PassAsync(id, 61);
        var free = await CountedAsync(desk);
        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => W.TreatedAsync(desk.Clerk, id, "NoAnswer")));
        Assert.Equal((1, 4), (together.Count(s => s is HttpStatusCode.NoContent), together.Count(s => s is HttpStatusCode.Conflict)));
        Assert.Equal("UnderReview", await StateAsync(desk.Clerk, id)); // still a question, not an answer
        Assert.Equal(free, await CountedAsync(desk)); // nothing is set aside
        Assert.Equal("NoAnswer", (await ReadAsync(desk.Reviewer, id)).GetProperty("treated")[0].GetProperty("reason").GetString());

        // The claim for that treatment gets nothing, whatever a reviewer types.
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        await SendAsync(desk, claim);
        Assert.Equal(("AuthorizationMissing", "0.00"), await LineAsync(desk.Reviewer, claim));
        using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "MeetsPlan", null, "20000.00"))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, decided.StatusCode);
        }

        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "20000.00"); // the insurer can still answer
        Assert.Equal(HttpStatusCode.Conflict, await W.TreatedAsync(desk.Clerk, id)); // and then no note is needed
    }

    [Fact]
    public async Task Files_are_locked_until_scanned_and_reach_only_the_insurance_desk_and_that_insurers_reviewers()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var world = new World(factory);
        using var auditor = (await world.StaffAsync(desk.Insurer.Organization, StaffRole.Auditor)).Client;
        using var front = (await world.StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk)).Client;
        using var billing = (await world.StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing)).Client;
        using var other = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await TakenAsync(desk);
        var seen = await VersionAsync(desk.Reviewer, id);
        factory.Scanner.Answer = ScanAnswer.Unavailable;
        var file = (await W.UploadAsync(desk.Clerk, id)).File;
        var path = $"{Root}/{id}/files/{file.GetProperty("id").GetGuid()}";
        Assert.Equal("Waiting", file.GetProperty("scan").GetString());
        Assert.Equal(HttpStatusCode.NotFound, await desk.Reviewer.StatusAsync($"{path}/content"));
        factory.Scanner.Answer = ScanAnswer.Clean;
        using (var scanned = await desk.Clerk.PostAsync($"{path}/scan"))
        {
            Assert.Equal(HttpStatusCode.OK, scanned.StatusCode);
        }

        foreach (var (who, expected) in new[]
        {
            (desk.Clerk, HttpStatusCode.OK), (desk.Reviewer, HttpStatusCode.OK), (desk.Insurer.Admin, HttpStatusCode.NotFound), (auditor, HttpStatusCode.NotFound), (front, HttpStatusCode.Forbidden),
            (billing, HttpStatusCode.Forbidden), (member, HttpStatusCode.Forbidden), (other.Clerk, HttpStatusCode.NotFound), (other.Reviewer, HttpStatusCode.NotFound),
        })
        {
            Assert.Equal(expected, await who.StatusAsync($"{path}/content"));
        }

        // The reviewer who decides must have seen the new file.
        await StepAsync(desk.Reviewer, id, "ask", HttpStatusCode.Conflict, version: seen);
        using (var removed = await desk.Clerk.SendAsync(HttpMethod.Delete, path, new { }))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, removed.StatusCode); // it may have been read
        }

        factory.Scanner.Answer = ScanAnswer.Infected;
        var bad = (await W.UploadAsync(desk.Clerk, id)).File;
        Assert.Equal("Infected", bad.GetProperty("scan").GetString());
        using (var removed = await desk.Clerk.SendAsync(HttpMethod.Delete, $"{Root}/{id}/files/{bad.GetProperty("id").GetGuid()}", new { }))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }

        factory.Scanner.Answer = ScanAnswer.Clean;
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await W.UploadAsync(desk.Clerk, id)).Status);
        }

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await W.UploadAsync(desk.Clerk, id)).Status); // five are enough
        Assert.Equal(HttpStatusCode.NotFound, (await W.UploadAsync(other.Clerk, id)).Status);
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "20000.00");
        Assert.Equal(HttpStatusCode.Conflict, (await W.UploadAsync(desk.Clerk, id)).Status);
    }

    [Fact]
    public async Task Unused_approval_is_withdrawn_before_the_day_of_care_with_a_reason_and_the_benefit_is_free()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var free = await CountedAsync(desk);
        var id = await ApprovedAsync(desk, Today.AddDays(3));
        Assert.NotEqual(free, await CountedAsync(desk));
        Assert.True((await ReadAsync(desk.Reviewer, id)).GetProperty("canWithdraw").GetBoolean());
        Assert.False((await ReadAsync(desk.Clerk, id)).GetProperty("canWithdraw").GetBoolean());
        var version = await VersionAsync(desk.Reviewer, id);
        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => W.WithdrawAsync(i % 2 == 0 ? desk.Reviewer : desk.SecondReviewer, id, version)));
        Assert.Equal((1, 4), (together.Count(r => r.Done is true), together.Count(r => r.Status is HttpStatusCode.Conflict)));
        Assert.Equal(free, await CountedAsync(desk));
        Assert.Equal("Withdrawn", await StateAsync(desk.Clerk, id));
        Assert.Contains("The plan was entered wrongly.", (await ReadAsync(desk.Clerk, id)).GetRawText(), StringComparison.Ordinal);
        Assert.Equal("The plan was entered wrongly.", Text((await member.JsonAsync("/api/v1/my/authorizations"))[0], "note"));
        Assert.Contains("Withdrawn", (await desk.Clerk.JsonAsync("/api/v1/notices")).GetRawText(), StringComparison.Ordinal);
        Assert.Equal("ReadWithdrawal", (await desk.Clerk.JsonAsync("/api/v1/work"))[0].GetProperty("next").GetString());
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await UseAsync(desk.Clerk, claim, id));

        // Never on the day of care, for something a claim uses, or after treatment was noted.
        var now = await ApprovedAsync(desk);
        Assert.Equal(HttpStatusCode.Conflict, (await W.WithdrawAsync(desk.Reviewer, now)).Status);
        var used = await ApprovedAsync(desk, Today.AddDays(2));
        Assert.Equal(HttpStatusCode.NoContent, await UseAsync(desk.Clerk, claim, used));
        Assert.Equal(HttpStatusCode.Conflict, (await W.WithdrawAsync(desk.Reviewer, used)).Status);
        Assert.Equal(HttpStatusCode.NoContent, await UseAsync(desk.Clerk, claim, used, remove: true));
        await StepAsync(desk.Clerk, now, "cancel");
        await StepAsync(desk.Clerk, used, "cancel");
        var treated = await TakenAsync(desk, Today.AddDays(2));
        Assert.Equal(HttpStatusCode.NoContent, await W.TreatedAsync(desk.Clerk, treated));
        await DecideAsync(desk.Reviewer, treated, HttpStatusCode.NoContent, "20000.00");
        Assert.Equal(HttpStatusCode.Conflict, (await W.WithdrawAsync(desk.Reviewer, treated)).Status);
    }

    [Fact]
    public async Task What_two_reviewers_approved_two_must_withdraw()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var id = await TakenAsync(desk, Today.AddDays(5), ("LASER", 1, "300000.00"));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "300000.00");
        await StepAsync(desk.SecondReviewer, id, "confirm");
        Assert.Equal((HttpStatusCode.OK, false), await W.WithdrawAsync(desk.Reviewer, id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await W.AgreeAsync(desk.Reviewer, id)); // not alone
        Assert.Equal(HttpStatusCode.Conflict, (await W.WithdrawAsync(desk.SecondReviewer, id)).Status);
        Assert.Equal(HttpStatusCode.NoContent, await W.AgreeAsync(desk.SecondReviewer, id, false));
        Assert.Equal("Approved", await StateAsync(desk.Clerk, id));
        Assert.Equal(HttpStatusCode.Conflict, await W.AgreeAsync(desk.SecondReviewer, id));
        Assert.Equal((HttpStatusCode.OK, false), await W.WithdrawAsync(desk.SecondReviewer, id));
        Assert.Equal(HttpStatusCode.NoContent, await W.AgreeAsync(desk.Reviewer, id));
        Assert.Equal("Withdrawn", await StateAsync(desk.Clerk, id));
        Assert.Equal(HttpStatusCode.Forbidden, (await W.WithdrawAsync(desk.Insurer.Admin, id, 1)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await W.WithdrawAsync(desk.Clerk, id, 1)).Status);
    }

    [Fact]
    public async Task Nobody_takes_back_an_approval_of_their_own_child()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory, Family.ChildBorn);
        var (parent, _) = await Family.StaffParentAsync(factory, desk.Insurer, StaffRole.ClaimsReviewer);
        using var _1 = parent;
        var id = await TakenAsync(desk, Today.AddDays(5), ("LASER", 1, "300000.00"));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "300000.00");
        await StepAsync(desk.SecondReviewer, id, "confirm");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await W.WithdrawAsync(parent, id)).Status);
        Assert.Equal((HttpStatusCode.OK, false), await W.WithdrawAsync(desk.Reviewer, id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await W.AgreeAsync(parent, id));
        var (me, insurer) = (await MemberPortalTests.UserIdAsync(parent), desk.Insurer.Organization.Id);
        Assert.Equal(false, await MemberPortalTests.AskAsync(me, insurer, $"SELECT app.may_withdraw('{id}')"));
        Assert.Equal(HttpStatusCode.NoContent, await W.AgreeAsync(desk.SecondReviewer, id));
    }

    [Fact]
    public async Task Insurer_sets_its_time_for_new_requests_only()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        const string settings = "/api/v1/insurer-settings/answer-time";
        var old = await RequestedAsync(desk);
        async Task<HttpStatusCode> SetAsync(SecureClient who, int hours, int lateDays)
        {
            using var response = await who.PostAsync(settings, new { hours, lateDays });
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await SetAsync(desk.Reviewer, 24, 30));
        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(desk.Insurer.Admin, 25, 14));
        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(desk.Insurer.Admin, 1, 1));
        await RequestedAsync(desk, Today.AddDays(-3), "It was an emergency.");
        Assert.Equal(HttpStatusCode.NoContent, await SetAsync(desk.Insurer.Admin, 24, 2));
        Assert.Equal((1, 24), ((await W.ClockAsync(desk.Clerk, old)).GetProperty("hours").GetInt32(), (await W.ClockAsync(desk.Clerk, await RequestedAsync(desk))).GetProperty("hours").GetInt32()));
        using (var late = await AskAsync(desk.Clerk, await CheckAsync(desk, Today.AddDays(-3)), Guid.NewGuid(), "It was an emergency.", ("LENS", 1, "20000.00")))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, late.StatusCode);
        }

        var line = (await desk.Insurer.Admin.JsonAsync("/api/v1/audit?area=settings"))[0];
        Assert.Equal("1 hours, 14 days to 24 hours, 2 days", Text(line, "detail"));
    }

    [Fact]
    public async Task Database_keeps_the_rules_of_waiting_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var other = await OpenAsync(factory);
        var (clinic, insurer) = (desk.Insurer.Clinic.Id, desk.Insurer.Organization.Id);
        var (clerk, reviewer, second, stranger) = (await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Reviewer), await MemberPortalTests.UserIdAsync(desk.SecondReviewer),
            await MemberPortalTests.UserIdAsync(other.Clerk));
        var waiting = await RequestedAsync(desk);
        await W.UploadAsync(desk.Clerk, waiting);
        var small = await ApprovedAsync(desk, Today.AddDays(3));
        var large = await TakenAsync(desk, Today.AddDays(5), ("LASER", 1, "300000.00"));
        await DecideAsync(desk.Reviewer, large, HttpStatusCode.NoContent, "300000.00");
        await StepAsync(desk.SecondReviewer, large, "confirm");
        await W.WithdrawAsync(desk.Reviewer, large);
        string Note(Guid to, Guid by, string reason, string on = "app_today") =>
            $"INSERT INTO app.treatment_notes (id, authorization_id, reason, treated_on, noted_by, noted_at) VALUES (gen_random_uuid(), '{to}', '{reason}', {(on == "app_today" ? $"'{Day(Today)}'" : $"'{on}'")}, '{by}', now())";
        string Withdraw(Guid what, Guid by, bool two) =>
            $"INSERT INTO app.authorization_withdrawals (id, authorization_id, reason, needs_second_person, asked_by, asked_at) VALUES (gen_random_uuid(), '{what}', 'A fictional reason.', {two}, '{by}', now())";
        const string bump = "version = version + 1";
        foreach (var (who, where, state, sql) in new[]
        {
            (clerk, clinic, "ZC003", Note(waiting, clerk, "NoAnswer")), (clerk, clinic, "ZC003", Note(waiting, reviewer, "Urgent")), (clerk, clinic, "ZC003", Note(small, clerk, "Urgent")), // before the time, for somebody else, after the answer
            (clerk, clinic, "ZC003", Note(waiting, clerk, "Urgent", Day(Today.AddDays(1)))), (clerk, clinic, "ZC003", Note(waiting, clerk, "Bored")), (reviewer, insurer, "ZC003", Note(waiting, reviewer, "Urgent")),
            (clerk, clinic, "42501", "DELETE FROM app.treatment_notes"), (clerk, clinic, "42501", $"UPDATE app.authorizations SET answer_hours = 24 WHERE id = '{waiting}'"),
            (clerk, clinic, "ZC003", $"DELETE FROM app.authorization_files WHERE authorization_id = '{waiting}'"), (clerk, clinic, "ZC003", $"UPDATE app.authorization_files SET scan = 'Infected' WHERE authorization_id = '{waiting}'"),
            (clerk, clinic, "ZC003", Withdraw(small, clerk, false)), (reviewer, insurer, "ZC003", Withdraw(large, second, true)), (reviewer, insurer, "ZC003", Withdraw(large, reviewer, false)), (reviewer, insurer, "ZC003", Withdraw(waiting, reviewer, false)),
            (reviewer, insurer, "ZC003", $"UPDATE app.authorizations SET state = 'Withdrawn', {bump} WHERE id = '{small}'"), // without a reason on record
            (reviewer, insurer, "ZC003", $"UPDATE app.authorizations SET state = 'Withdrawn', {bump} WHERE id = '{large}'"), // the second reviewer has not agreed
            (reviewer, insurer, "23514", $"UPDATE app.authorization_withdrawals SET agreed = true, answered_by = '{reviewer}', answered_at = now() WHERE authorization_id = '{large}'"),
            (clerk, clinic, "ZC003", $"UPDATE app.authorizations SET state = 'Withdrawn', {bump} WHERE id = '{small}'"), (clerk, clinic, "ZC003", $"UPDATE app.authorizations SET {bump} WHERE id = '{small}'"),
            (clerk, clinic, "42501", $"SELECT * FROM app.answer_clock('{waiting}')"),
        })
        {
            try
            {
                await MemberPortalTests.RefusedAsync(who, where, state, sql);
            }
            catch (Exception problem) when (problem is Xunit.Sdk.XunitException)
            {
                Assert.Fail($"{sql}: {problem.Message}");
            }
        }

        // Too late to withdraw: a claim uses it, care is today, the patient was treated. The same attempt works for an approval in time.
        Task TooLateAsync(Guid what) => MemberPortalTests.RefusedAsync(reviewer, insurer, "ZC003", Withdraw(what, reviewer, false));
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        Assert.Equal(HttpStatusCode.NoContent, await UseAsync(desk.Clerk, claim, small));
        await TooLateAsync(small);
        Assert.Equal(HttpStatusCode.NoContent, await UseAsync(desk.Clerk, claim, small, remove: true));
        Assert.Equal((HttpStatusCode.OK, true), await W.WithdrawAsync(desk.Reviewer, small));
        await TooLateAsync(await ApprovedAsync(desk));
        var treated = await TakenAsync(desk, Today.AddDays(2));
        Assert.Equal(HttpStatusCode.NoContent, await W.TreatedAsync(desk.Clerk, treated));
        await DecideAsync(desk.Reviewer, treated, HttpStatusCode.NoContent, "20000.00");
        await TooLateAsync(treated);

        // The clinic never learns that withdrawing was asked. Another clinic learns nothing at all.
        Assert.Equal(0L, await MemberPortalTests.AskAsync(clerk, clinic, "SELECT count(*) FROM app.authorization_withdrawals"));
        Assert.Equal(2L, await MemberPortalTests.AskAsync(second, insurer, "SELECT count(*) FROM app.authorization_withdrawals"));
        foreach (var from in new[] { "treatment_notes", "authorization_files", $"answer_clocks(ARRAY['{waiting}'::uuid])", $"visit_requests('{waiting}')" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(stranger, other.Insurer.Clinic.Id, $"SELECT count(*) FROM app.{from}"));
        }

        Assert.Null(await MemberPortalTests.AskAsync(stranger, other.Insurer.Clinic.Id, $"SELECT app.answered_in_time('{insurer}')") is DBNull ? null : "a number");
    }
}

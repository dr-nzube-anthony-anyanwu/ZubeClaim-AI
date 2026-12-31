using System.Net;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.Family;

namespace ZubeClaim.Tests.Portals;

/// <summary>A verified parent or guardian sees one child, until the insurer ends it or the child turns 18 (ADR-038, TR-86).</summary>
public sealed class GuardianTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static DateOnly Today => Insurer.Today;

    [Theory]
    [InlineData("2008-12-31", "2026-12-31")]
    [InlineData("2008-02-29", "2026-02-28")]
    [InlineData("2010-03-01", "2028-03-01")]
    public async Task Child_turns_18_on_the_same_day_in_our_code_and_in_the_database(string born, string adult)
    {
        Assert.Equal(DateOnly.Parse(adult, System.Globalization.CultureInfo.InvariantCulture), GuardianLink.AdultFrom(DateOnly.Parse(born, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(adult, await AuthorizationDesk.OwnerAsync($"SELECT app.adult_from('{born}')::text"));
    }

    [Fact]
    public void Link_needs_a_child_an_adult_with_an_account_and_a_proof_that_fits()
    {
        var now = DateTimeOffset.UtcNow;
        var (insurer, person, admin) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        InsuredMember Member(int age, int days = 0, Guid? user = null, Guid? at = null) => InsuredMember.Create(at ?? insurer, $"SYN-{Guid.NewGuid():N}"[..20], "Fictional Person", Today.AddYears(-age).AddDays(days), user, now);
        var (child, parent) = (Member(9), Member(40, 0, person));
        GuardianLink Make(InsuredMember c, InsuredMember g, GuardianRelation relation = GuardianRelation.Parent, GuardianProof proof = GuardianProof.BirthCertificate, Guid? by = null) =>
            GuardianLink.Create(c, g, relation, proof, by ?? admin, now);
        Assert.Equal((child.Id, parent.Id, person), (Make(child, parent).ChildId, Make(child, parent).GuardianId, Make(child, parent).GuardianUserId));
        _ = Make(Member(18, 1), parent); // 18 tomorrow
        _ = Make(child, parent, GuardianRelation.LegalGuardian, GuardianProof.CourtPaper);
        foreach (var refused in new Action[]
        {
            () => Make(Member(18), parent), // 18 today
            () => Make(child, Member(18, 1, person)), () => Make(child, Member(40)), () => Make(child, child), () => Make(Member(9, at: Guid.NewGuid()), parent),
            () => Make(child, parent, by: person), () => Make(Member(9, 0, admin), parent), () => Make(child, parent, GuardianRelation.LegalGuardian),
        })
        {
            Assert.Throws<DomainRuleException>(refused);
        }
    }

    [Fact]
    public async Task Verified_parent_sees_what_the_child_sees_and_nothing_mixes()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory, ChildBorn);
        var id = desk.Insurer.MemberId;
        using var child = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var (adult, parent) = await AdultAsync(factory, desk.Insurer);
        using var _ = parent;
        // The parent has cover and a check too. Without them, mixed records would look the same as separate ones.
        await desk.Insurer.AddAsync("/api/v1/enrollments", new { memberId = adult, planVersionId = desk.Insurer.VersionId, startsOn = desk.Insurer.EnrolledFrom, endsOn = desk.Insurer.EnrolledTo });
        var parentNumber = Assert.Single((await parent.JsonAsync("/api/v1/my/coverage")).EnumerateArray()).GetProperty("memberNumber").GetString()!;
        Assert.Equal("Covered", (await desk.Insurer.AnswerAsync(number: parentNumber, born: new DateOnly(1984, 2, 3))).GetProperty("outcome").GetString());
        await AuthorizationDesk.ApprovedAsync(desk);
        var claim = await desk.UnderReviewAsync();
        using (await ClaimDesk.DecideAsync(desk.Reviewer, claim, "ServiceNotCovered", "Not covered by this plan.", "0.00"))
        {
        }

        await ExpectNothingAsync(parent, id, claim); // being an adult of the same insurer is not enough
        await LinkAsync(desk.Insurer, adult);
        var seen = Assert.Single((await parent.JsonAsync("/api/v1/my/children")).EnumerateArray());
        Assert.Equal((id, "Fictional Member", "Parent", AuthorizationDesk.Day(ChildBorn.AddYears(18).AddDays(-1))),
            (seen.GetProperty("id").GetGuid(), seen.GetProperty("name").GetString(), seen.GetProperty("relation").GetString(), seen.GetProperty("lastDay").GetString()));
        foreach (var page in new[] { "coverage", "claims", $"claims/{claim}", "authorizations", "cover-checks" })
        {
            var own = (await child.JsonAsync($"/api/v1/my/{page}")).GetRawText();
            Assert.Equal(own, (await parent.JsonAsync(Of(id, page))).GetRawText());
            Assert.NotEqual("[]", own);
        }

        // The parent's own pages stay the parent's own, and the child sees nothing of the parent.
        Assert.Equal(parentNumber, Assert.Single((await parent.JsonAsync("/api/v1/my/coverage")).EnumerateArray()).GetProperty("memberNumber").GetString());
        Assert.Equal((1, 0, 0), ((await parent.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength(), (await parent.JsonAsync("/api/v1/my/claims")).GetArrayLength(),
            (await parent.JsonAsync("/api/v1/my/authorizations")).GetArrayLength()));

        Assert.Equal(HttpStatusCode.NotFound, await parent.StatusAsync($"/api/v1/my/claims/{claim}"));
        await ExpectNothingAsync(child, adult, claim);
        foreach (var path in new[] { "/api/v1/claims", $"/api/v1/claims/{claim}", "/api/v1/visits", Links, "/api/v1/audit" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await parent.StatusAsync(path));
        }

        Assert.Contains((await desk.Insurer.Admin.JsonAsync("/api/v1/audit")).EnumerateArray(), l => l.GetProperty("action").GetString() == "member.guardian_linked");
        var link = (await desk.Insurer.Admin.JsonAsync(Links))[0];
        Assert.Equal(("Parent", "BirthCertificate", true), (link.GetProperty("relation").GetString(), link.GetProperty("proof").GetString(), link.GetProperty("isActive").GetBoolean()));
    }

    [Fact]
    public async Task Other_families_other_insurers_and_staff_see_no_child()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, null, ChildBorn);
        var claim = await desk.SubmittedAsync();
        var (parent, link, _) = await ParentAsync(factory, desk.Insurer);
        using var _1 = parent;
        var (_, neighbour) = await AdultAsync(factory, desk.Insurer);
        using var _2 = neighbour;
        using var elsewhere = await Insurer.CreateAsync(factory, null, ChildBorn);
        var (otherParent, _, _) = await ParentAsync(factory, elsewhere); // a real parent, of another child
        using var _3 = otherParent;
        foreach (var outsider in new[] { neighbour, desk.Reviewer, desk.Insurer.Admin })
        {
            await ExpectNothingAsync(outsider, desk.Insurer.MemberId, claim);
        }

        foreach (var page in new[] { "coverage", "claims", $"claims/{claim}", "authorizations", "cover-checks" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await otherParent.StatusAsync(Of(desk.Insurer.MemberId, page)));
        }

        Assert.Equal(HttpStatusCode.NotFound, await otherParent.StatusAsync(Of(elsewhere.MemberId, $"claims/{claim}"))); // the right child, somebody else's claim
        Assert.Equal(0, (await elsewhere.Admin.JsonAsync(Links)).EnumerateArray().Count(l => l.GetProperty("id").GetGuid() == link));
        Assert.Equal(HttpStatusCode.NotFound, (await TryLinkAsync(elsewhere.Admin, desk.Insurer.MemberId, elsewhere.MemberId)).Status);
        using var end = await elsewhere.Admin.PostAsync($"{Links}/{link}/end");
        Assert.Equal(HttpStatusCode.NotFound, end.StatusCode);
        Assert.Equal(1, (await parent.JsonAsync("/api/v1/my/children")).GetArrayLength());
    }

    [Fact]
    public async Task Access_ends_with_the_link_the_account_or_the_eighteenth_birthday()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, null, ChildBorn);
        var (insurer, child) = (desk.Insurer, desk.Insurer.MemberId);
        var claim = await desk.SubmittedAsync();
        var (parent, link, member) = await ParentAsync(factory, insurer);
        using var _ = parent;
        async Task<int> SeenAsync() => (await parent.JsonAsync("/api/v1/my/children")).GetArrayLength();
        Task BornAsync(DateOnly day) => AuthorizationDesk.OwnerAsync($"UPDATE app.insured_members SET date_of_birth = '{AuthorizationDesk.Day(day)}' WHERE id = '{child}'");

        await BornAsync(Today.AddYears(-18).AddDays(1)); // 18 tomorrow
        Assert.Equal(1, await SeenAsync());
        await BornAsync(Today.AddYears(-18));
        await ExpectNothingAsync(parent, child, claim);
        Assert.False((await insurer.Admin.JsonAsync(Links))[0].GetProperty("isActive").GetBoolean());
        await BornAsync(ChildBorn);
        Assert.Equal(1, await SeenAsync());

        await insurer.ExpectAsync(HttpMethod.Post, $"{Links}/{link}/end", new { }, HttpStatusCode.NoContent);
        await ExpectNothingAsync(parent, child, claim);
        await insurer.ExpectAsync(HttpMethod.Post, $"{Links}/{link}/end", new { }, HttpStatusCode.NoContent); // twice changes nothing

        await LinkAsync(insurer, member); // checked again, linked again
        Assert.Equal(1, await SeenAsync());
        await insurer.ExpectAsync(HttpMethod.Delete, $"/api/v1/insured-members/{member}/account", new { }, HttpStatusCode.NoContent);
        await ExpectNothingAsync(parent, child, claim);
        using var successor = await MemberDesk.JoinAsync(factory, insurer, member); // somebody else gets the parent's record
        await ExpectNothingAsync(successor, child, claim);
        Assert.Equal(2, (await insurer.Admin.JsonAsync("/api/v1/audit")).EnumerateArray().Count(l => l.GetProperty("action").GetString() == "member.guardian_ended"));
    }

    [Fact]
    public async Task Administrator_cannot_link_an_adult_a_stranger_a_missing_account_or_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory, null, ChildBorn);
        var (parent, client) = await AdultAsync(factory, insurer);
        using var _ = client;
        async Task<HttpStatusCode> Link(Guid child, Guid guardian, string relation = "Parent", string proof = "BirthCertificate") => (await TryLinkAsync(insurer.Admin, child, guardian, relation, proof)).Status;
        var (partner, noAccount) = (await MemberAsync(insurer, new DateOnly(1986, 7, 8)), await MemberAsync(insurer));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Link(partner, parent)); // a partner is an adult
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Link(insurer.MemberId, noAccount));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Link(insurer.MemberId, parent, "LegalGuardian"));
        Assert.Equal(HttpStatusCode.NotFound, await Link(insurer.MemberId, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.BadRequest, await Link(insurer.MemberId, parent, "Neighbour"));

        // An account without two-step sign-in is not enough.
        var world = new World(factory);
        var simple = await world.PersonAsync();
        using var simpleClient = await world.SignedInAsync(simple);
        var simpleMember = await MemberAsync(insurer);
        await MemberDesk.AcceptAsync(simpleClient, await MemberDesk.InviteAsync(factory, insurer.Admin, simpleMember, simple.Email));
        var answer = await TryLinkAsync(insurer.Admin, insurer.MemberId, simpleMember);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);
        Assert.Contains("two-step", answer.Text, StringComparison.Ordinal);

        // An administrator with a child here needs a colleague.
        var (admin, person, _) = await world.StaffAsync(insurer.Organization, StaffRole.InsurerAdmin);
        using var _2 = admin;
        var own = await MemberAsync(insurer);
        await MemberDesk.AcceptAsync(admin, await MemberDesk.InviteAsync(factory, insurer.Admin, own, person.Email));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await TryLinkAsync(admin, insurer.MemberId, own)).Status);
        Assert.Equal(HttpStatusCode.Created, await Link(insurer.MemberId, own));

        // Five times at the same moment makes one link.
        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Link(insurer.MemberId, parent)));
        Assert.Equal((1, 4), (together.Count(s => s is HttpStatusCode.Created), together.Count(s => s is HttpStatusCode.Conflict)));
    }

    [Fact]
    public async Task Parent_appeals_for_the_child_and_the_record_says_so()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, null, ChildBorn);
        using var child = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var (parent, _, _) = await ParentAsync(factory, desk.Insurer);
        using var _1 = parent;
        var id = await desk.UnderReviewAsync();
        using (await ClaimDesk.DecideAsync(desk.Reviewer, id, "ServiceNotCovered", "Not covered by this plan.", "0.00"))
        {
        }

        var page = Of(desk.Insurer.MemberId, $"claims/{id}");
        var version = (await parent.JsonAsync(page)).GetProperty("claim").GetProperty("version").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AppealAsync(parent, id, version)); // not as if it were the parent's own claim
        using (var late = await parent.PostAsync($"{page}/appeal", new { version = version - 1, message = "Please look at this again." }))
        {
            Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        }

        using (var appealed = await parent.PostAsync($"{page}/appeal", new { version, message = "Please look at this again." }))
        {
            Assert.Equal(HttpStatusCode.NoContent, appealed.StatusCode);
        }

        static (bool Me, bool Member, bool Guardian) Who(JsonElement claim)
        {
            var last = claim.GetProperty("steps").EnumerateArray().Last();
            return (last.GetProperty("byMe").GetBoolean(), last.GetProperty("byMember").GetBoolean(), last.GetProperty("byGuardian").GetBoolean());
        }

        Assert.Equal((true, true, true), Who(await parent.JsonAsync(page)));
        Assert.Equal((false, true, true), Who(await child.JsonAsync($"/api/v1/my/claims/{id}")));
        var step = (await desk.Clerk.JsonAsync($"/api/v1/claims/{id}")).GetProperty("history").EnumerateArray().Last();
        Assert.Equal((false, true, true), (step.GetProperty("byUs").GetBoolean(), step.GetProperty("byMember").GetBoolean(), step.GetProperty("byGuardian").GetBoolean()));
        var line = (await desk.Insurer.Admin.JsonAsync("/api/v1/audit")).EnumerateArray().Single(l => l.GetProperty("action").GetString() == "claim.appealed_by_guardian");
        Assert.Equal("A parent or guardian", line.GetProperty("who").GetString());
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take");
    }

    [Fact]
    public async Task Staff_never_decide_confirm_or_pay_for_their_own_child_even_after_the_link_ended()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory, await AuthorizationDesk.OpenAsync(factory, ChildBorn));
        var (claims, insurer) = (desk.Claims, desk.Claims.Insurer);
        var (reviewer, reviewerLink) = await StaffParentAsync(factory, insurer, StaffRole.ClaimsReviewer);
        var (officer, officerLink) = await StaffParentAsync(factory, insurer, StaffRole.SettlementOfficer);
        using var _1 = reviewer;
        using var _2 = officer;
        Assert.Equal(1, (await reviewer.JsonAsync("/api/v1/my/children")).GetArrayLength());

        async Task<Guid> CheckAllAsync()
        {
            var request = await AuthorizationDesk.RequestedAsync(claims);
            await AuthorizationDesk.StepAsync(reviewer, request, "take", HttpStatusCode.UnprocessableEntity);
            await AuthorizationDesk.StepAsync(claims.Clerk, request, "cancel");
            var waiting = await claims.SubmittedAsync();
            await ClaimDesk.StepAsync(reviewer, waiting, "take", HttpStatusCode.UnprocessableEntity);
            var large = await claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
            using (await ClaimDesk.DecideAsync(claims.Reviewer, large, "MeetsPlan", null, "300000.00"))
            {
            }

            Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(claims.Reviewer, large));
            var confirm = new { version = await ClaimDesk.VersionAsync(reviewer, large), agreed = true, note = "A remark." };
            await ClaimDesk.ExpectAsync(reviewer, $"{large}/confirm", confirm, HttpStatusCode.UnprocessableEntity);
            await ClaimDesk.ExpectAsync(claims.SecondReviewer, $"{large}/confirm", confirm with { agreed = false });
            foreach (var key in new[] { "NewClaims", "SecondApprovals", "NewAuthorizations" })
            {
                Assert.Equal(0, AuthorizationDesk.Count(await reviewer.JsonAsync("/api/v1/dashboard"), key));
            }

            var approved = await desk.ApprovedAsync();
            using (var prepare = await officer.PostAsync("/api/v1/settlements", new { claimId = approved }))
            {
                Assert.Equal(HttpStatusCode.UnprocessableEntity, prepare.StatusCode);
            }

            var payment = await desk.PreparedAsync(approved);
            await FinanceDesk.StepAsync(officer, payment, "authorize", HttpStatusCode.UnprocessableEntity);
            Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, payment, "authorize")); // a colleague may
            return waiting;
        }

        await CheckAllAsync();
        await insurer.ExpectAsync(HttpMethod.Post, $"{Links}/{reviewerLink}/end", new { }, HttpStatusCode.NoContent);
        await insurer.ExpectAsync(HttpMethod.Post, $"{Links}/{officerLink}/end", new { }, HttpStatusCode.NoContent);
        await CheckAllAsync();
    }

    [Fact]
    public async Task Database_keeps_the_rules_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, null, ChildBorn);
        var (insurer, child) = (desk.Insurer.Organization.Id, desk.Insurer.MemberId);
        var claim = await desk.SubmittedAsync();
        var (parent, link, member) = await ParentAsync(factory, desk.Insurer);
        using var _1 = parent;
        var (other, stranger) = await AdultAsync(factory, desk.Insurer);
        using var _2 = stranger;
        var partner = await MemberAsync(desk.Insurer, new DateOnly(1986, 7, 8));
        var (admin, reviewer, parentId, strangerId) = (await MemberPortalTests.UserIdAsync(desk.Insurer.Admin), await MemberPortalTests.UserIdAsync(desk.Reviewer),
            await MemberPortalTests.UserIdAsync(parent), await MemberPortalTests.UserIdAsync(stranger));

        // Asking for a child opens nothing without a valid link, and with one only that child.
        Assert.Equal(1L, await SeenAsync(parentId, child));
        Assert.Equal(0L, await SeenAsync(parentId, null));
        foreach (var (who, whom) in new[] { (strangerId, child), (parentId, partner), (parentId, member), (admin, child), (reviewer, child) })
        {
            Assert.Equal(0L, await SeenAsync(who, whom));
        }

        string Insert(Guid c, Guid g, Guid user, Guid by, string relation = "Parent") =>
            $"INSERT INTO app.guardian_links (id, insurer_id, child_id, guardian_id, guardian_user_id, relation, proof, created_by, created_at) VALUES (gen_random_uuid(), '{insurer}', '{c}', '{g}', '{user}', '{relation}', 'BirthCertificate', '{by}', now())";
        foreach (var (who, state, sql) in new[]
        {
            (reviewer, "42501", Insert(child, other, strangerId, reviewer)), (admin, "42501", Insert(child, other, strangerId, reviewer)), // not an administrator, or in somebody's name
            (admin, "ZC003", Insert(partner, other, strangerId, admin)), (admin, "ZC003", Insert(child, other, parentId, admin)), (admin, "ZC003", Insert(child, partner, strangerId, admin)),
            (admin, "ZC003", Insert(child, child, strangerId, admin)), (admin, "23514", Insert(child, other, strangerId, admin, "Neighbour")), (admin, "23514", Insert(child, other, strangerId, admin, "LegalGuardian")),
            (admin, "42501", "DELETE FROM app.guardian_links"), (admin, "42501", $"UPDATE app.guardian_links SET child_id = '{partner}' WHERE id = '{link}'"),
            (admin, "ZC003", $"UPDATE app.guardian_links SET ended_at = now(), ended_by = '{reviewer}' WHERE id = '{link}'"),
            (admin, "42501", $"SELECT app.concerns_me('{child}')"), (admin, "42501", "SELECT * FROM app.viewed_members()"),
        })
        {
            await MemberPortalTests.RefusedAsync(who, insurer, state, sql);
        }

        Assert.Equal(0L, await MemberPortalTests.AskAsync(reviewer, insurer, "SELECT count(*) FROM app.guardian_links"));
        Assert.Equal(1L, await MemberPortalTests.AskAsync(admin, insurer, "SELECT count(*) FROM app.guardian_links"));
        await desk.Insurer.ExpectAsync(HttpMethod.Post, $"{Links}/{link}/end", new { }, HttpStatusCode.NoContent);
        await MemberPortalTests.RefusedAsync(admin, insurer, "ZC003", $"UPDATE app.guardian_links SET ended_at = NULL, ended_by = NULL WHERE id = '{link}'");
        Assert.Equal(0L, await SeenAsync(parentId, child));

        async Task<object?> SeenAsync(Guid who, Guid? whom)
        {
            await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
            await connection.OpenAsync(Cancel);
            await using var transaction = await connection.BeginTransactionAsync(Cancel);
            await using var set = new NpgsqlCommand($"SELECT set_config('app.user_id', '{who}', true), set_config('app.org_id', '', true), set_config('app.child_id', '{whom}', true)", connection);
            await set.ExecuteNonQueryAsync(Cancel);
            await using var ask = new NpgsqlCommand($"SELECT count(*) FROM app.my_claims() WHERE id = '{claim}'", connection);
            return await ask.ExecuteScalarAsync(Cancel);
        }
    }
}

using System.Net;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Accounts;

public sealed class SignInResetTests
{
    private const string NewPassword = "a brand new fictional phrase";

    [Fact]
    public async Task Reset_gives_a_fresh_start_once_and_ends_old_sessions()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var insurer = await World.OrganizationAsync(OrganizationType.Insurer);
        var (adminClient, _, _) = await world.StaffAsync(insurer, StaffRole.InsurerAdmin);
        var (reviewerClient, reviewer, membership) = await world.StaffAsync(insurer, StaffRole.ClaimsReviewer);
        using var admin = adminClient;
        using var oldSession = reviewerClient;

        using var started = await admin.PostAsync($"/api/v1/organizations/{insurer.Id}/staff/{membership.Id}/reset-sign-in");
        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);
        var token = await world.LastInvitationTokenAsync(after: '#');
        using var visitor = new SecureClient(factory);
        using var weak = await visitor.PostAsync("/api/v1/auth/finish-reset", new { token, newPassword = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await oldSession.StatusAsync("/api/v1/me")); // nothing happened yet
        using var done = await visitor.PostAsync("/api/v1/auth/finish-reset", new { token, newPassword = NewPassword });
        using var again = await visitor.PostAsync("/api/v1/auth/finish-reset", new { token, newPassword = NewPassword + "!" });

        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await oldSession.StatusAsync("/api/v1/me"));
        using var oldPassword = await visitor.SignInAsync(reviewer.Email, reviewer.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        using var signedIn = await world.SignedInAsync(reviewer with { Password = NewPassword, Secret = null });

        // The role still needs two steps, so nothing opens until a new phone is set up.
        Assert.True((await signedIn.JsonAsync("/api/v1/me")).GetProperty("mustSetUpTwoSteps").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, await signedIn.StatusAsync("/api/v1/plans"));
    }

    [Fact]
    public async Task Administrator_cannot_take_over_someone_who_belongs_elsewhere()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (adminClient, _, adminMembership) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var admin = adminClient;
        var alsoElsewhere = await world.PersonAsync();
        var first = await World.JoinAsync(alsoElsewhere, clinic, StaffRole.ProviderClerk);
        await World.JoinAsync(alsoElsewhere, await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderClerk);
        var alsoInsured = await world.PersonAsync();
        var second = await World.JoinAsync(alsoInsured, clinic, StaffRole.ProviderClerk);
        await World.InsuredMemberAsync(await World.OrganizationAsync(OrganizationType.Insurer), alsoInsured.UserId);
        var stranger = await World.JoinAsync(await world.PersonAsync(), await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderClerk);

        foreach (var (membership, expected) in new[]
        {
            (first, HttpStatusCode.UnprocessableEntity), (second, HttpStatusCode.UnprocessableEntity),
            (stranger, HttpStatusCode.NotFound), (adminMembership, HttpStatusCode.NotFound),
        })
        {
            using var response = await admin.PostAsync($"/api/v1/organizations/{clinic.Id}/staff/{membership.Id}/reset-sign-in");
            Assert.Equal(expected, response.StatusCode);
        }
    }

    [Fact]
    public async Task Link_stops_working_if_the_person_joins_another_organization_first()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (adminClient, _, _) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var admin = adminClient;
        var person = await world.PersonAsync();
        var membership = await World.JoinAsync(person, clinic, StaffRole.ProviderClerk);
        using var started = await admin.PostAsync($"/api/v1/organizations/{clinic.Id}/staff/{membership.Id}/reset-sign-in");
        var token = await world.LastInvitationTokenAsync(after: '#');
        await World.JoinAsync(person, await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderClerk);

        using var visitor = new SecureClient(factory);
        using var refused = await visitor.PostAsync("/api/v1/auth/finish-reset", new { token, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        using var unchanged = await world.SignedInAsync(person);
        Assert.Equal(HttpStatusCode.OK, await unchanged.StatusAsync("/api/v1/me"));
    }
}

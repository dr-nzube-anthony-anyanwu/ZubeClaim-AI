using System.Net;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Tenancy;

/// <summary>Through the API: can one organization reach another's data?</summary>
public sealed class SeparationTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(OrganizationType.Provider, StaffRole.ProviderAdmin)]
    [InlineData(OrganizationType.Insurer, StaffRole.InsurerAdmin)]
    public async Task Administrator_reaches_only_their_own_organization(OrganizationType type, StaffRole role)
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var mine = await World.OrganizationAsync(type);
        var theirs = await World.OrganizationAsync(type);
        var victim = await World.JoinAsync(await world.PersonAsync(), theirs, role);
        var (client, _, _) = await world.StaffAsync(mine, role);
        using var attacker = client;

        Assert.Equal(HttpStatusCode.OK, await attacker.StatusAsync($"/api/v1/organizations/{mine.Id}"));
        Assert.Equal(HttpStatusCode.OK, await attacker.StatusAsync($"/api/v1/organizations/{mine.Id}/staff"));

        var target = $"/api/v1/organizations/{theirs.Id}";
        Assert.Equal(HttpStatusCode.NotFound, await attacker.StatusAsync(target));
        Assert.Equal(HttpStatusCode.NotFound, await attacker.StatusAsync(target + "/staff"));
        await Refused(attacker, HttpMethod.Patch, target, new { displayName = "Taken over" });
        await Refused(attacker, HttpMethod.Post, target + "/invitations", new { email = "spy@people.example", role = role.ToString() });
        await Refused(attacker, HttpMethod.Patch, $"{target}/staff/{victim.Id}", new { role = role.ToString(), status = "Suspended" });
        // The other organization's record, addressed through the attacker's own organization.
        await Refused(attacker, HttpMethod.Patch, $"/api/v1/organizations/{mine.Id}/staff/{victim.Id}", new { role = role.ToString(), status = "Suspended" });
        await Refused(attacker, HttpMethod.Post, "/api/v1/me/active-organization", new { organizationId = theirs.Id });

        // A record that exists elsewhere looks exactly like one that does not exist.
        Assert.Equal(HttpStatusCode.NotFound, await attacker.StatusAsync($"/api/v1/organizations/{Guid.NewGuid()}"));
        var listed = (await attacker.JsonAsync("/api/v1/organizations")).EnumerateArray().Select(o => o.GetProperty("id").GetGuid());
        Assert.Equal([mine.Id], listed);
    }

    [Fact]
    public async Task Insured_members_are_visible_only_to_their_insurer_and_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var insurer = await World.OrganizationAsync(OrganizationType.Insurer);
        var otherInsurer = await World.OrganizationAsync(OrganizationType.Insurer);
        var person = await world.PersonAsync();
        var member = await World.InsuredMemberAsync(insurer, person.UserId);
        var neighbour = await World.InsuredMemberAsync(insurer);
        await World.InsuredMemberAsync(otherInsurer);

        var (own, _, _) = await world.StaffAsync(insurer, StaffRole.ClaimsReviewer);
        var (other, _, _) = await world.StaffAsync(otherInsurer, StaffRole.InsurerAdmin);
        var (provider, _, _) = await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderAdmin);
        var (platform, _, _) = await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator);
        var self = await world.SignedInAsync(person);
        using var _1 = own;
        using var _2 = other;
        using var _3 = provider;
        using var _4 = platform;
        using var _5 = self;

        Assert.Equal(2, await CountAsync(own));
        Assert.Equal(1, await CountAsync(other));
        Assert.Equal(0, await CountAsync(provider));
        Assert.Equal(0, await CountAsync(platform));
        Assert.Equal(0, await CountAsync(self)); // members have their own view, never this list

        var record = $"/api/v1/insured-members/{member.Id}";
        Assert.Equal(HttpStatusCode.OK, await own.StatusAsync(record));
        Assert.Equal(HttpStatusCode.NotFound, await self.StatusAsync(record));
        Assert.Equal(HttpStatusCode.NotFound, await self.StatusAsync($"/api/v1/insured-members/{neighbour.Id}"));
        foreach (var outsider in new[] { other, provider, platform })
        {
            Assert.Equal(HttpStatusCode.NotFound, await outsider.StatusAsync(record));
        }
    }

    [Fact]
    public async Task Clerk_cannot_act_as_administrator_and_nobody_promotes_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (clerkClient, _, clerkMembership) = await world.StaffAsync(clinic, StaffRole.ProviderClerk);
        var (adminClient, _, adminMembership) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var clerk = clerkClient;
        using var admin = adminClient;
        var staff = $"/api/v1/organizations/{clinic.Id}/staff";

        Assert.Equal(HttpStatusCode.Forbidden, await clerk.StatusAsync(staff));
        await Refused(clerk, HttpMethod.Patch, $"{staff}/{clerkMembership.Id}", new { role = "ProviderAdmin", status = "Active" }, HttpStatusCode.Forbidden);
        await Refused(clerk, HttpMethod.Post, $"/api/v1/organizations/{clinic.Id}/invitations", new { email = "x@people.example", role = "ProviderAdmin" }, HttpStatusCode.Forbidden);
        await Refused(admin, HttpMethod.Patch, $"{staff}/{adminMembership.Id}", new { role = "ProviderClerk", status = "Active" }, HttpStatusCode.UnprocessableEntity);
        await Refused(admin, HttpMethod.Patch, $"{staff}/{clerkMembership.Id}", new { role = "PlatformOperator", status = "Active" }, HttpStatusCode.UnprocessableEntity);
        await Refused(admin, HttpMethod.Post, $"/api/v1/organizations/{clinic.Id}/invitations", new { email = "x@people.example", role = "PlatformOperator" }, HttpStatusCode.UnprocessableEntity);
        await Refused(admin, HttpMethod.Post, "/api/v1/organizations", new { type = "Provider", displayName = "Mine", administratorEmail = "x@people.example", verification = "MetInPerson" }, HttpStatusCode.Forbidden);

        // A suspension works at once, in the middle of the clerk's session.
        Assert.Equal(HttpStatusCode.OK, await clerk.StatusAsync($"/api/v1/organizations/{clinic.Id}"));
        using var suspended = await admin.SendAsync(HttpMethod.Patch, $"{staff}/{clerkMembership.Id}", new { role = "ProviderClerk", status = "Suspended" });
        Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await clerk.StatusAsync($"/api/v1/organizations/{clinic.Id}"));
    }

    [Fact]
    public async Task Invitation_adds_the_right_person_once_and_only_as_offered()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var platformOrganization = await World.OrganizationAsync(OrganizationType.Platform);
        var (platformClient, _, _) = await world.StaffAsync(platformOrganization, StaffRole.PlatformOperator);
        using var platform = platformClient;
        var email = $"{Guid.NewGuid():N}@people.example";
        using var created = await platform.PostAsync("/api/v1/organizations", new { type = "Provider", displayName = "ZC-Fictional New Clinic", administratorEmail = email, verification = "MetInPerson" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var clinicId = JsonDocument.Parse(await created.Content.ReadAsStringAsync(Cancel)).RootElement.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, await platform.StatusAsync($"/api/v1/organizations/{clinicId}/staff"));
        var token = await world.LastInvitationTokenAsync();

        using var guest = new SecureClient(factory);
        using var weak = await guest.PostAsync("/api/v1/auth/accept-invitation", new { token, displayName = "Fictional Admin", password = "short" });
        using var accepted = await guest.PostAsync("/api/v1/auth/accept-invitation", new { token, displayName = "Fictional Admin", password = "a long fictional phrase" });
        using var second = new SecureClient(factory);
        using var reused = await second.PostAsync("/api/v1/auth/accept-invitation", new { token, displayName = "Someone Else", password = "a long fictional phrase" });
        using var guessed = await second.PostAsync("/api/v1/auth/accept-invitation", new { token = "guess", displayName = "Someone Else", password = "a long fictional phrase" });

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, reused.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, guessed.StatusCode);
        var me = await guest.JsonAsync("/api/v1/me");
        Assert.Equal(email, me.GetProperty("email").GetString());
        Assert.Equal(clinicId, me.GetProperty("organization").GetProperty("id").GetGuid());
        Assert.Equal("ProviderAdmin", me.GetProperty("organization").GetProperty("role").GetString());
        Assert.DoesNotContain(token, factory.Logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invitation_for_an_existing_account_works_only_for_that_person()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (adminClient, _, _) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var admin = adminClient;
        var invited = await world.PersonAsync();
        using var sent = await admin.PostAsync($"/api/v1/organizations/{clinic.Id}/invitations", new { email = invited.Email, role = "ProviderClerk" });
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var token = await world.LastInvitationTokenAsync();
        using var stranger = await world.SignedInAsync(await world.PersonAsync());
        using var guest = new SecureClient(factory);
        using var right = await world.SignedInAsync(invited);

        using var byStranger = await stranger.PostAsync("/api/v1/auth/accept-invitation", new { token });
        using var byGuest = await guest.PostAsync("/api/v1/auth/accept-invitation", new { token, displayName = "Not Them", password = "a long fictional phrase" });
        using var byRight = await right.PostAsync("/api/v1/auth/accept-invitation", new { token });

        Assert.Contains("sign-in", await byStranger.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Contains("sign-in", await byGuest.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, await guest.StatusAsync("/api/v1/me"));
        Assert.Contains("done", await byRight.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(1, (await right.JsonAsync("/api/v1/me")).GetProperty("memberships").GetArrayLength());
        Assert.Equal(0, (await stranger.JsonAsync("/api/v1/me")).GetProperty("memberships").GetArrayLength());
    }

    private static async Task<int> CountAsync(SecureClient client) =>
        (await client.JsonAsync("/api/v1/insured-members")).GetArrayLength();

    private static async Task Refused(SecureClient client, HttpMethod method, string path, object body,
        HttpStatusCode expected = HttpStatusCode.NotFound)
    {
        using var response = await client.SendAsync(method, path, body);
        Assert.Equal(expected, response.StatusCode);
    }
}

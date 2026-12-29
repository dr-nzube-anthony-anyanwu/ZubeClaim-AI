using System.Net;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Portals;

public sealed class PlatformTests
{
    [Fact]
    public async Task Operator_sees_totals_and_no_records()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.UnderReviewAsync();
        using var platform = await OperatorAsync(factory);

        var view = await platform.JsonAsync("/api/v1/platform");
        var insurer = view.GetProperty("organizations").EnumerateArray().Single(o => o.GetProperty("id").GetGuid() == desk.Insurer.Organization.Id);
        Assert.Equal((3L, 1L), (insurer.GetProperty("staff").GetInt64(), insurer.GetProperty("claims").GetInt64()));
        Assert.True(view.GetProperty("health").GetProperty("signInsToday").GetInt64() > 0);
        foreach (var hidden in new[] { desk.Insurer.MemberNumber, "@people.example", id.ToString(), "Fictional Person" })
        {
            Assert.DoesNotContain(hidden, view.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }

        foreach (var path in new[] { "/api/v1/claims", $"/api/v1/claims/{id}", $"/api/v1/claims/{id}/documents/{Guid.NewGuid()}/content", "/api/v1/dashboard", "/api/v1/settlements", "/api/v1/ledger", "/api/v1/enrollments", "/api/v1/plans" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await platform.StatusAsync(path));
        }

        Assert.Equal(HttpStatusCode.NotFound, await platform.StatusAsync($"/api/v1/my/claims/{id}"));
        Assert.Equal(0, (await platform.JsonAsync("/api/v1/insured-members")).GetArrayLength());
        foreach (var client in new[] { desk.Insurer.Admin, desk.Clerk, desk.Reviewer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync("/api/v1/platform"));
        }
    }

    [Fact]
    public async Task Suspending_an_organization_stops_its_staff_at_once_and_can_be_undone()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var platform = await OperatorAsync(factory);
        var status = $"/api/v1/platform/organizations/{desk.Insurer.Organization.Id}/status";
        Assert.Equal(HttpStatusCode.OK, await desk.Reviewer.StatusAsync("/api/v1/claims"));

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(desk.Insurer.Admin, status, new { status = "Suspended" }));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(platform, status, new { status = "Suspended" }));
        Assert.Equal(HttpStatusCode.Forbidden, await desk.Reviewer.StatusAsync("/api/v1/claims")); // the same, still signed-in browser
        Assert.Equal(HttpStatusCode.Forbidden, await desk.Insurer.Admin.StatusAsync("/api/v1/audit"));
        Assert.Equal(HttpStatusCode.OK, await desk.Clerk.StatusAsync("/api/v1/claims")); // the clinic is another organization
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(platform, status, new { status = "Active" }));
        Assert.Equal(HttpStatusCode.OK, await desk.Reviewer.StatusAsync("/api/v1/claims"));

        var own = (await platform.JsonAsync("/api/v1/me")).GetProperty("organization").GetProperty("id").GetGuid();
        Assert.NotEqual(HttpStatusCode.NoContent, await SendAsync(platform, $"/api/v1/platform/organizations/{own}/status", new { status = "Suspended" }));

        // The database agrees, even without our code.
        var admin = await MemberPortalTests.UserIdAsync(desk.Insurer.Admin);
        var operatorId = await MemberPortalTests.UserIdAsync(platform);
        await MemberPortalTests.RefusedAsync(admin, desk.Insurer.Organization.Id, "ZC003",
            $"UPDATE app.organizations SET status = 'Suspended' WHERE id = '{desk.Insurer.Organization.Id}'");
        await MemberPortalTests.RefusedAsync(operatorId, own, "ZC003",
            $"UPDATE app.organizations SET display_name = 'Renamed' WHERE id = '{desk.Insurer.Organization.Id}'");
    }

    [Fact]
    public async Task Only_administrator_can_be_reset_by_the_operator_and_the_link_goes_to_that_person()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (adminClient, admin, _) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var before = adminClient;
        using var platform = await OperatorAsync(factory);
        var reset = $"/api/v1/platform/organizations/{clinic.Id}/reset-administrator";

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(before, reset, new { }));
        using (var started = await platform.PostAsync(reset))
        {
            Assert.Equal(HttpStatusCode.NoContent, started.StatusCode); // no email, no name, no link in the answer
        }

        var letter = await File.ReadAllTextAsync(new DirectoryInfo(factory.OutboxDirectory).GetFiles().OrderBy(f => f.LastWriteTimeUtc).Last().FullName, TestContext.Current.CancellationToken);
        Assert.Contains(admin.Email, letter, StringComparison.Ordinal);
        using var anyone = new SecureClient(factory);
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(anyone, "/api/v1/auth/finish-reset",
            new { token = await world.LastInvitationTokenAsync(), newPassword = "another long fictional phrase" }));
        Assert.Equal(HttpStatusCode.Unauthorized, await before.StatusAsync("/api/v1/me"));

        // With a second administrator, that one can help instead.
        var (second, _, _) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var _1 = second;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync(platform, reset, new { }));
    }

    private static async Task<SecureClient> OperatorAsync(ApiFactory factory) =>
        (await new World(factory).StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator)).Client;

    private static async Task<HttpStatusCode> SendAsync(SecureClient client, string path, object body)
    {
        using var response = await client.PostAsync(path, body);
        return response.StatusCode;
    }
}

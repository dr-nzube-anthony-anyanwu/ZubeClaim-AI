using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Tenancy;

/// <summary>Requests for an account (ADR-032): the first place where somebody we do not know can leave data behind.</summary>
public sealed class AccessRequestTests : IAsyncLifetime
{
    private const string Ask = "/api/v1/access-requests";
    private const string List = "/api/v1/platform/access-requests";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>The limit counts all open requests, so each test starts with none. Only the test database has this table to clear.</summary>
    public async ValueTask InitializeAsync() => await OwnerAsync("DELETE FROM app.access_requests");
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Approved_request_becomes_an_organization_whose_administrator_can_join_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        var (name, email) = Fresh();

        Assert.Equal(HttpStatusCode.Accepted, await SendAsync(visitor, Ask, Form(name, email)));
        var request = await FindAsync(platform, name);
        Assert.Equal(("Waiting", email, "Lagos"), (Text(request, "state"), Text(request, "email"), Text(request, "city")));
        Assert.Empty(Directory.GetFiles(factory.OutboxDirectory)); // asking alone sends nothing and creates nothing
        Assert.Equal(0L, await OwnerAsync($"SELECT count(*) FROM app.organizations WHERE display_name = '{name}'"));

        var approve = $"{List}/{Text(request, "id")}/approve";
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(platform, approve, new { })); // no verification, no approval
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(platform, approve, new { verification = "TrustMe" }));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(platform, approve, new { verification = "CalledPublicNumber" }));
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(platform, approve, new { verification = "CalledPublicNumber" }));
        Assert.Equal(1L, await OwnerAsync($"SELECT count(*) FROM app.organizations WHERE display_name = '{name}'"));

        var join = new { token = await new World(factory).LastInvitationTokenAsync(), displayName = "Fictional Admin", password = "a long fictional phrase" };
        Assert.Equal(HttpStatusCode.OK, await SendAsync(visitor, "/api/v1/auth/accept-invitation", join));
        var me = await visitor.JsonAsync("/api/v1/me");
        Assert.Equal(("ProviderAdmin", email, true), (Text(me.GetProperty("memberships")[0], "role"), Text(me, "email"), me.GetProperty("mustSetUpTwoSteps").GetBoolean()));
        using var second = new SecureClient(factory);
        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(second, "/api/v1/auth/accept-invitation", join));

        var activity = (await platform.JsonAsync("/api/v1/audit")).GetRawText();
        Assert.Contains("CalledPublicNumber", activity, StringComparison.Ordinal);
        Assert.DoesNotContain(email, activity, StringComparison.Ordinal);
        Assert.DoesNotContain(email, factory.Logs.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refused_request_creates_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        var (name, email) = Fresh();
        await SendAsync(visitor, Ask, Form(name, email));
        var id = Text(await FindAsync(platform, name), "id");

        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(platform, $"{List}/{id}/refuse", new { }));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(platform, $"{List}/{id}/refuse", new { reason = "CouldNotVerify" }));
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(platform, $"{List}/{id}/approve", new { verification = "MetInPerson" }));
        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(platform, $"{List}/{Guid.NewGuid()}/refuse", new { reason = "Incomplete" }));

        Assert.Equal("CouldNotVerify", Text(await FindAsync(platform, name), "refusal"));
        Assert.Equal(0L, await OwnerAsync($"SELECT count(*) FROM app.organizations WHERE display_name = '{name}'"));
        Assert.Empty(Directory.GetFiles(factory.OutboxDirectory));
    }

    [Fact]
    public async Task Answer_is_the_same_whoever_asks_and_a_repeat_is_not_stored()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var known = await new World(factory).PersonAsync(); // this email already has an account
        using var visitor = new SecureClient(factory);
        var (name, email) = Fresh();

        var answers = new List<string>();
        foreach (var form in new[] { Form(name, email), Form(name, email), Form(name.ToUpperInvariant(), email.ToUpperInvariant()), Form("ZC-Fictional Other", known.Email) })
        {
            using var response = await visitor.PostAsync(Ask, form);
            answers.Add($"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)} {response.Headers.Location} {response.Headers.Contains("Set-Cookie")}");
        }

        Assert.Single(answers.Distinct());
        Assert.Equal(2L, await OwnerAsync("SELECT count(*) FROM app.access_requests"));
    }

    [Fact]
    public async Task Nobody_can_ask_for_a_role_or_approve_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        var (name, email) = Fresh();

        Assert.Equal(HttpStatusCode.Accepted, await SendAsync(visitor, Ask, new
        {
            type = "Provider", organizationName = name, city = "Lagos", contactName = "Fictional Person", jobTitle = "Manager", email, mayActForOrganization = true,
            role = "PlatformOperator", state = "Approved", verification = "MetInPerson", organizationId = Guid.NewGuid(), decidedBy = Guid.NewGuid(),
        }));
        Assert.Equal("Waiting", await OwnerAsync($"SELECT state FROM app.access_requests WHERE organization_name = '{name}' AND verification IS NULL AND organization_id IS NULL"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync(visitor, Ask, Form(name, email) with { Type = "Platform" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync(visitor, Ask, Form(name, email) with { MayActForOrganization = false }));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(visitor, Ask, Form(name, "not an email")));
        using var forged = new HttpRequestMessage(HttpMethod.Post, Ask) { Content = System.Net.Http.Json.JsonContent.Create(Form(name, email)) };
        using var refused = await visitor.Http.SendAsync(forged, Cancel); // without the anti-forgery token
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Theory]
    [InlineData("ZC-Fictional\u202Eeviltcif", false)] // turns the text around
    [InlineData("ZC-Fictional\u200BClinic", false)] // invisible
    [InlineData("ZC-Fictional\nClinic", false)]
    [InlineData("<script>alert(1)</script>", true)] // ordinary text for us; the page shows it as text
    [InlineData("ZC-Fictional Clínic Ọ̀ṣun", true)]
    public void Names_that_hide_something_are_refused(string name, bool allowed)
    {
        var create = () => AccessRequestForm.Create(OrganizationType.Provider, name, "Lagos", "Fictional Person", "Manager", "a@people.example", true);
        if (allowed)
        {
            Assert.Equal(name, create().OrganizationName);
        }
        else
        {
            Assert.Throws<DomainRuleException>(create);
        }
    }

    [Fact]
    public async Task Limits_hold_for_one_caller_and_for_all_together()
    {
        await using (var strict = new ApiFactory { RealDatabase = true, AccessRequestsPerHour = 3 })
        {
            using var visitor = new SecureClient(strict);
            var results = new List<HttpStatusCode>();
            for (var i = 0; i < 4; i++)
            {
                var (name, email) = Fresh();
                results.Add(await SendAsync(visitor, Ask, Form(name, email)));
            }

            Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests], results);
        }

        await OwnerAsync("INSERT INTO app.access_requests (id, type, organization_name, city, contact_name, job_title, email, normalized_email, state, created_at) " +
            "SELECT gen_random_uuid(), 'Provider', 'ZC-Fictional ' || g, 'x', 'x', 'x', 'x' || g, 'X' || g, 'Waiting', now() FROM generate_series(1, 92) g"); // with the three above: 95
        await using var factory = new ApiFactory { RealDatabase = true };
        var all = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            using var visitor = new SecureClient(factory); // each its own browser
            var (name, email) = Fresh();
            return await SendAsync(visitor, Ask, Form(name, email));
        }));

        const string waiting = "SELECT count(*) FROM app.access_requests WHERE state = 'Waiting'";
        var accepted = all.Count(s => s is HttpStatusCode.Accepted);
        Assert.All(all.Where(s => s is not HttpStatusCode.Accepted), s => Assert.Equal(HttpStatusCode.ServiceUnavailable, s)); // told honestly, never a false success
        Assert.Equal(95L + accepted, await OwnerAsync(waiting)); // every "accepted" was kept, and nothing else
        Assert.InRange(accepted, 1, 5);

        // "Full" and "too busy" look the same from outside. On an overloaded computer some of the twelve were only too busy, so the rest is filled one by one.
        for (var place = accepted; place <= 5; place++)
        {
            using var visitor = new SecureClient(factory);
            var (name, email) = Fresh();
            Assert.Equal(place < 5 ? HttpStatusCode.Accepted : HttpStatusCode.ServiceUnavailable, await SendAsync(visitor, Ask, Form(name, email)));
        }

        Assert.Equal(100L, await OwnerAsync(waiting));
    }

    [Fact]
    public async Task Only_the_operator_reaches_requests_in_the_api_and_in_the_database()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        using var desk = await ClaimDesk.OpenAsync(factory);
        var (name, email) = Fresh();
        await SendAsync(visitor, Ask, Form(name, email));
        var id = Text(await FindAsync(platform, name), "id");

        Assert.Equal(HttpStatusCode.Unauthorized, await visitor.StatusAsync(List));
        foreach (var client in new[] { desk.Insurer.Admin, desk.Clerk, desk.Reviewer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(List));
            Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(client, $"{List}/{id}/approve", new { verification = "MetInPerson" }));
            Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(client, $"{List}/{id}/refuse", new { reason = "Incomplete" }));
        }

        // The database agrees, even without our code.
        var insurer = desk.Insurer.Organization.Id;
        var admin = await MemberPortalTests.UserIdAsync(desk.Insurer.Admin);
        var operatorId = await MemberPortalTests.UserIdAsync(platform);
        var own = (await platform.JsonAsync("/api/v1/me")).GetProperty("organization").GetProperty("id").GetGuid();
        const string denied = PostgresErrorCodes.InsufficientPrivilege;
        foreach (var sql in new[] { "SELECT * FROM app.access_requests", "UPDATE app.access_requests SET state = 'Approved'", "DELETE FROM app.access_requests", "SELECT app.clean_access_requests()" })
        {
            await MemberPortalTests.RefusedAsync(operatorId, own, denied, sql);
        }

        Assert.Equal(0L, await MemberPortalTests.AskAsync(admin, insurer, "SELECT count(*) FROM app.access_request_list()"));
        Assert.Equal(0L, await MemberPortalTests.AskAsync(admin, insurer, $"SELECT count(*) FROM app.hold_access_request('{id}')"));
        Assert.Equal(DBNull.Value, await MemberPortalTests.AskAsync(admin, insurer, $"SELECT app.refuse_access_request('{id}', 'Incomplete')"));
        // Not even the operator can attach a request to an organization that already works.
        Assert.Equal(DBNull.Value, await MemberPortalTests.AskAsync(operatorId, own, $"SELECT app.approve_access_request('{id}', '{insurer}', 'MetInPerson')"));
        Assert.Equal("Waiting", Text(await FindAsync(platform, name), "state"));
    }

    [Fact]
    public async Task Two_operators_approving_at_once_create_one_organization()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var first = await OperatorAsync(factory);
        using var second = await OperatorAsync(factory);
        var (name, email) = Fresh();
        await SendAsync(visitor, Ask, Form(name, email));
        var approve = $"{List}/{Text(await FindAsync(first, name), "id")}/approve";

        var results = await Task.WhenAll(new[] { first, second, first, second }.Select(c => SendAsync(c, approve, new { verification = "MetInPerson" })));

        Assert.Single(results, r => r is HttpStatusCode.NoContent);
        Assert.Equal(3, results.Count(r => r is HttpStatusCode.Conflict));
        Assert.Equal(1L, await OwnerAsync($"SELECT count(*) FROM app.organizations WHERE display_name = '{name}'"));
        Assert.Equal(1L, await OwnerAsync($"SELECT count(*) FROM app.invitations i JOIN app.organizations o ON o.id = i.organization_id WHERE o.display_name = '{name}'"));
    }

    [Fact]
    public async Task Operator_is_warned_about_a_name_that_looks_like_an_existing_organization()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        var existing = await World.OrganizationAsync(OrganizationType.Insurer);
        var (name, email) = Fresh();
        var copy = existing.DisplayName.Replace("-", " ", StringComparison.Ordinal).ToUpperInvariant() + "!";

        await SendAsync(visitor, Ask, Form(copy, email));
        await SendAsync(visitor, Ask, Form(name, email));

        Assert.Equal(existing.DisplayName, Text(await FindAsync(platform, copy), "similarName"));
        Assert.Equal(JsonValueKind.Null, (await FindAsync(platform, name)).GetProperty("similarName").ValueKind);
    }

    [Fact]
    public async Task Personal_details_disappear_after_thirty_days()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        var (waiting, refused, young) = (Fresh().Name, Fresh().Name, Fresh().Name);
        foreach (var name in new[] { waiting, refused, young })
        {
            await SendAsync(visitor, Ask, Form(name, Fresh().Email));
        }

        await SendAsync(platform, $"{List}/{Text(await FindAsync(platform, refused), "id")}/refuse", new { reason = "Incomplete" });
        await OwnerAsync($"UPDATE app.access_requests SET created_at = now() - interval '31 days', decided_at = decided_at - interval '31 days' WHERE organization_name IN ('{waiting}', '{refused}')");
        Assert.DoesNotContain(waiting, (await platform.JsonAsync(List)).GetRawText(), StringComparison.Ordinal); // hidden even before the clean-up

        Assert.Equal(2, await factory.Services.GetRequiredService<AccessRequestCleaner>().RunOnceAsync(Cancel));
        Assert.Equal(0, await factory.Services.GetRequiredService<AccessRequestCleaner>().RunOnceAsync(Cancel));

        Assert.Equal(2L, await OwnerAsync("SELECT count(*) FROM app.access_requests WHERE num_nulls(city, contact_name, job_title, email, normalized_email) = 5"));
        Assert.Equal(("Expired", "Refused", "Waiting"), (Text(await FindAsync(platform, waiting), "state"), Text(await FindAsync(platform, refused), "state"), Text(await FindAsync(platform, young), "state")));
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(platform, $"{List}/{Text(await FindAsync(platform, waiting), "id")}/approve", new { verification = "MetInPerson" }));
    }

    [Fact]
    public async Task First_invitation_can_be_sent_again_only_until_somebody_joins()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        using var platform = await OperatorAsync(factory);
        var name = Fresh().Name;
        using var created = await platform.PostAsync("/api/v1/organizations", new { type = "Insurer", displayName = name, administratorEmail = Fresh().Email, verification = "KnownPartner" });
        var id = (await created.Content.ReadAsStringAsync(Cancel)) is var text ? JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid() : default;
        var mistyped = await world.LastInvitationTokenAsync();
        var again = $"/api/v1/platform/organizations/{id}/invitation";

        var right = Fresh().Email;
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(platform, again, new { email = right }));
        var newest = await world.LastInvitationTokenAsync();
        using var stranger = new SecureClient(factory);
        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(stranger, "/api/v1/auth/accept-invitation", new { token = mistyped, displayName = "Stranger", password = "a long fictional phrase" }));
        using var admin = new SecureClient(factory);
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync((await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Provider), StaffRole.ProviderAdmin)).Client, again, new { email = right }));
        Assert.Equal(HttpStatusCode.OK, await SendAsync(admin, "/api/v1/auth/accept-invitation", new { token = newest, displayName = "Right Person", password = "a long fictional phrase" }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync(platform, again, new { email = right }));
        var own = (await platform.JsonAsync("/api/v1/me")).GetProperty("organization").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(platform, $"/api/v1/platform/organizations/{own}/invitation", new { email = right }));

        // The database refuses it too: before this change it would have let the operator add an administrator to a working organization.
        var operatorId = await MemberPortalTests.UserIdAsync(platform);
        await MemberPortalTests.RefusedAsync(operatorId, own, PostgresErrorCodes.InsufficientPrivilege,
            $"INSERT INTO app.invitations (id, organization_id, email, role, token_hash, invited_by, created_at, expires_at) VALUES (gen_random_uuid(), '{id}', 'X', 'InsurerAdmin', '\\x{Guid.NewGuid():N}', '{operatorId}', now(), now() + interval '1 day')");
    }

    [Fact]
    public async Task Switched_off_form_stores_nothing_and_an_organization_needs_a_verification()
    {
        await using var factory = new ApiFactory { RealDatabase = true, AccessRequestsOpen = false };
        using var visitor = new SecureClient(factory);
        using var platform = await OperatorAsync(factory);
        var (name, email) = Fresh();

        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(visitor, Ask, Form(name, email)));
        Assert.Equal(0L, await OwnerAsync("SELECT count(*) FROM app.access_requests"));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(platform, "/api/v1/organizations", new { type = "Provider", displayName = name, administratorEmail = email }));
    }

    private sealed record RequestBody(string Type, string OrganizationName, string City, string ContactName, string JobTitle, string Email, bool MayActForOrganization);

    private static RequestBody Form(string name, string email) => new("Provider", name, "Lagos", "Fictional Person", "Practice manager", email, true);
    private static (string Name, string Email) Fresh() => ($"ZC-Asks {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@people.example");
    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    private static async Task<JsonElement> FindAsync(SecureClient platform, string name) =>
        (await platform.JsonAsync(List)).EnumerateArray().Single(r => Text(r, "organizationName") == name);

    private static async Task<SecureClient> OperatorAsync(ApiFactory factory) =>
        (await new World(factory).StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator)).Client;

    private static async Task<HttpStatusCode> SendAsync(SecureClient client, string path, object body)
    {
        using var response = await client.PostAsync(path, body);
        return response.StatusCode;
    }

    private static async Task<object?> OwnerAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteScalarAsync(Cancel);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Accounts;

public sealed class SignInTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sign_in_sets_a_protected_cookie_and_sign_out_ends_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var person = await new World(factory).PersonAsync();
        using var client = new SecureClient(factory);

        using var response = await client.SignInAsync(person.Email, person.Password);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-zubeclaim=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, await client.StatusAsync("/api/v1/me"));

        // Someone who copied the cookie before sign-out must not be able to use it afterwards.
        using var thief = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        thief.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        Assert.Equal(HttpStatusCode.OK, (await thief.GetAsync("/api/v1/me", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/sign-out")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.GetAsync("/api/v1/me", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await client.StatusAsync("/api/v1/me"));
    }

    [Fact]
    public async Task Sign_out_everywhere_ends_other_devices()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var person = await world.PersonAsync();
        using var phone = await world.SignedInAsync(person);
        using var laptop = await world.SignedInAsync(person);

        using var response = await laptop.PostAsync("/api/v1/auth/sign-out-everywhere");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await phone.StatusAsync("/api/v1/me"));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer_then_the_account_locks()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var person = await new World(factory).PersonAsync();
        using var client = new SecureClient(factory);

        using var unknown = await client.SignInAsync("nobody@people.example", person.Password);
        using var wrong = await client.SignInAsync(person.Email, "not the password at all");
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(await WithoutIdAsync(unknown), await WithoutIdAsync(wrong));

        for (var i = 0; i < 4; i++)
        {
            (await client.SignInAsync(person.Email, "not the password at all")).Dispose();
        }

        using var locked = await client.SignInAsync(person.Email, person.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.DoesNotContain(person.Password, factory.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(person.Email, factory.Logs.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Real_password_protection_is_slow_on_purpose()
    {
        await using var factory = new ApiFactory { EnvironmentName = "Production", RealPasswordCost = true };
        var options = factory.Services.GetRequiredService<IOptions<PasswordHasherOptions>>().Value;
        Assert.True(options.IterationCount >= 210_000);
        Assert.Equal(PasswordHasherCompatibilityMode.IdentityV3, options.CompatibilityMode);
    }

    [Fact]
    public async Task Password_attempts_are_rate_limited()
    {
        await using var factory = new ApiFactory { RealDatabase = true, CredentialsPerMinute = 3 };
        using var client = new SecureClient(factory);
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            using var response = await client.SignInAsync($"nobody{i}@people.example", "wrong password here");
            answers.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized,
            HttpStatusCode.TooManyRequests], answers);
    }

    [Theory]
    [InlineData(29, HttpStatusCode.OK)]
    [InlineData(31, HttpStatusCode.Unauthorized)]
    public async Task Session_ends_after_thirty_idle_minutes(int minutes, HttpStatusCode expected)
    {
        var clock = new MovableClock();
        await using var factory = new ApiFactory { RealDatabase = true, Clock = clock };
        var world = new World(factory);
        using var client = await world.SignedInAsync(await world.PersonAsync());

        clock.Advance(TimeSpan.FromMinutes(minutes));

        Assert.Equal(expected, await client.StatusAsync("/api/v1/me"));
    }

    [Fact]
    public async Task Busy_session_still_ends_after_eight_hours()
    {
        var clock = new MovableClock();
        await using var factory = new ApiFactory { RealDatabase = true, Clock = clock };
        var world = new World(factory);
        using var client = await world.SignedInAsync(await world.PersonAsync());
        for (var i = 0; i < 23; i++)
        {
            clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, await client.StatusAsync("/api/v1/me"));
        }

        clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.Unauthorized, await client.StatusAsync("/api/v1/me"));
    }

    [Fact]
    public async Task Administrator_without_two_steps_can_do_nothing_until_it_is_set_up()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var person = await world.PersonAsync();
        await World.JoinAsync(person, clinic, StaffRole.ProviderAdmin);
        using var client = await world.SignedInAsync(person);
        var staff = $"/api/v1/organizations/{clinic.Id}/staff";

        Assert.True((await client.JsonAsync("/api/v1/me")).GetProperty("mustSetUpTwoSteps").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(staff));
        using (var wrong = await client.PostAsync("/api/v1/auth/two-steps/begin", new { password = "not my password" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }

        using var begin = await client.PostAsync("/api/v1/auth/two-steps/begin", new { password = person.Password });
        var secret = (await begin.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("secret").GetString()!;
        using var other = await world.SignedInAsync(person);
        using var finish = await client.PostAsync("/api/v1/auth/two-steps/finish", new { code = World.Code(secret) });
        var codes = (await finish.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("recoveryCodes");

        Assert.Equal(10, codes.GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, await client.StatusAsync(staff));
        Assert.Equal(HttpStatusCode.Unauthorized, await other.StatusAsync("/api/v1/me"));

        // The app's secret and the recovery codes are encrypted in the database.
        await using var database = World.SetupDatabase();
        var stored = await database.UserTokens.Where(t => t.UserId == person.UserId).Select(t => t.Value).ToListAsync(Cancel);
        Assert.Equal(2, stored.Count);
        Assert.DoesNotContain(stored, value => value!.Contains(secret, StringComparison.Ordinal) ||
            value.Contains(codes[0].GetString()!, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Two_step_codes_are_required_and_work_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var person = await new World(factory).PersonAsync(twoSteps: true);
        using var client = new SecureClient(factory);
        var code = World.Code(person.Secret!);

        using var passwordOnly = await client.SignInAsync(person.Email, person.Password);
        Assert.Contains("\"code\"", await passwordOnly.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, await client.StatusAsync("/api/v1/me"));

        using var first = await client.SignInAsync(person.Email, person.Password, code);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var thief = new SecureClient(factory);
        using var again = await thief.SignInAsync(person.Email, person.Password, code);
        Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_ends_other_sessions()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var person = await world.PersonAsync();
        using var mine = await world.SignedInAsync(person);
        using var other = await world.SignedInAsync(person);

        using var tooShort = await mine.PostAsync("/api/v1/auth/change-password", new { currentPassword = person.Password, newPassword = "short" });
        using var changed = await mine.PostAsync("/api/v1/auth/change-password",
            new { currentPassword = person.Password, newPassword = "another fictional pass phrase" });

        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await mine.StatusAsync("/api/v1/me"));
        Assert.Equal(HttpStatusCode.Unauthorized, await other.StatusAsync("/api/v1/me"));
    }

    private static async Task<string> WithoutIdAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        return string.Join('|', json.RootElement.EnumerateObject().Where(p => p.Name != "requestId").Select(p => p.ToString()));
    }
}

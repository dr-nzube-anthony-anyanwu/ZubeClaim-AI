using System.Net;
using System.Text.Json;

namespace ZubeClaim.Tests.Support;

/// <summary>Connects a fictional person to an insurance record, the way the insurer's administrator does it.</summary>
public static class MemberDesk
{
    public static async Task<SecureClient> JoinAsync(ApiFactory factory, Insurer insurer, Guid? memberId = null)
    {
        var world = new World(factory);
        var person = await world.PersonAsync(twoSteps: true);
        var client = await world.SignedInAsync(person);
        var token = await InviteAsync(factory, insurer.Admin, memberId ?? insurer.MemberId, person.Email);
        Assert.Equal(HttpStatusCode.OK, await AcceptAsync(client, token));
        return client;
    }

    public static async Task<string> InviteAsync(ApiFactory factory, SecureClient admin, Guid memberId, string email)
    {
        using var invited = await admin.PostAsync($"/api/v1/insured-members/{memberId}/account", new { email });
        Assert.Equal(HttpStatusCode.NoContent, invited.StatusCode);
        return await new World(factory).LastInvitationTokenAsync();
    }

    public static async Task<HttpStatusCode> AcceptAsync(SecureClient client, string token)
    {
        using var response = await client.PostAsync("/api/v1/auth/accept-invitation", new { token });
        return response.StatusCode;
    }

    public static async Task<string> StateAsync(SecureClient member, Guid claim) =>
        (await member.JsonAsync($"/api/v1/my/claims/{claim}")).GetProperty("claim").GetProperty("state").GetString()!;

    public static async Task<HttpStatusCode> AppealAsync(SecureClient member, Guid claim, int? version = null)
    {
        version ??= (await member.JsonAsync($"/api/v1/my/claims/{claim}")).GetProperty("claim").GetProperty("version").GetInt32();
        using var response = await member.PostAsync($"/api/v1/my/claims/{claim}/appeal", new { version, message = "Please look at this again." });
        return response.StatusCode;
    }

    public static JsonElement Tile(JsonElement dashboard, string key) =>
        dashboard.EnumerateArray().Single(t => t.GetProperty("key").GetString() == key);
}

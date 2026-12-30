using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ZubeClaim.Tests.Support;

/// <summary>Visits through the API, with the plan of <see cref="AuthorizationDesk"/>: LENS and LASER need an authorization, CONSULT and BASIC do not.</summary>
public static class VisitDesk
{
    public const string Root = "/api/v1/visits";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public sealed record Line(string Code, int Quantity, string Price, string Eye = "NotStated");

    public static async Task<Guid> OpenedAsync(ClaimDesk desk, DateOnly? date = null, params Line[] lines)
    {
        var id = await OpenAsync(desk.Clerk, await AuthorizationDesk.CheckAsync(desk, date));
        if (lines.Length > 0)
        {
            await FillAsync(desk.Clerk, id, lines);
        }

        return id;
    }

    public static async Task<Guid> OpenAsync(SecureClient client, Guid check)
    {
        using var response = await client.PostAsync(Root, new { eligibilityCheckId = check });
        Assert.True(response.StatusCode is HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancel));
        return await IdAsync(response);
    }

    public static Task<JsonElement> ReadAsync(SecureClient client, Guid id) => client.JsonAsync($"{Root}/{id}");

    public static async Task<HttpStatusCode> TryFillAsync(SecureClient client, Guid id, string? referredBy = null, DateOnly? referredOn = null, int? version = null, params Line[] lines)
    {
        version ??= (await ReadAsync(client, id)).GetProperty("version").GetInt32();
        using var response = await client.PostAsync($"{Root}/{id}/content", new
        {
            version, referredBy, referredOn,
            lines = lines.Select(l => new { serviceCode = l.Code, quantity = l.Quantity, unitPrice = l.Price, eye = l.Eye }),
        });
        return response.StatusCode;
    }

    public static async Task FillAsync(SecureClient client, Guid id, params Line[] lines) => Assert.Equal(HttpStatusCode.NoContent, await TryFillAsync(client, id, lines: lines));

    public static async Task<HttpStatusCode> StepAsync(SecureClient client, Guid id, string step)
    {
        using var response = await client.PostAsync($"{Root}/{id}/{step}", new { version = (await ReadAsync(client, id)).GetProperty("version").GetInt32() });
        return response.StatusCode;
    }

    /// <summary>Asks for an authorization for the services with these positions in the visit.</summary>
    public static async Task<HttpResponseMessage> AskAsync(SecureClient client, Guid id, Guid key, string? late, params int[] positions)
    {
        var lines = (await ReadAsync(client, id)).GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("id").GetGuid()).ToList();
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Root}/{id}/authorizations")
        {
            Content = JsonContent.Create(new { reason = "A fictional reason for care.", lateReason = late, lineIds = positions.Select(p => lines[p]) }),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", key.ToString());
        return await client.Http.SendAsync(request, Cancel);
    }

    /// <summary>Asked from the visit, and approved in full.</summary>
    public static async Task<Guid> ApprovedAsync(ClaimDesk desk, Guid visit, string allowed, params int[] positions)
    {
        using var response = await AskAsync(desk.Clerk, visit, Guid.NewGuid(), null, positions);
        Assert.True(response.StatusCode is HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancel));
        var id = await IdAsync(response);
        await AuthorizationDesk.StepAsync(desk.Reviewer, id, "take");
        await AuthorizationDesk.DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, allowed);
        return id;
    }

    public static async Task<Guid> ClaimAsync(SecureClient client, Guid visit, bool again = false)
    {
        using var response = await client.PostAsync($"{Root}/{visit}/claim", new { again });
        Assert.True(response.StatusCode is HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancel));
        return await IdAsync(response);
    }

    public static async Task<HttpStatusCode> TryClaimAsync(SecureClient client, Guid visit, bool again = false)
    {
        using var response = await client.PostAsync($"{Root}/{visit}/claim", new { again });
        return response.StatusCode;
    }

    public static async Task<List<(string Code, string Price, string? Authorization)>> LinesAsync(SecureClient client, Guid claim) =>
        [.. (await client.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("revisions").EnumerateArray().Last().GetProperty("lines").EnumerateArray()
            .Select(l => (l.GetProperty("serviceCode").GetString()!, l.GetProperty("unitPrice").GetString()!, l.GetProperty("authorizationId").GetString()))];

    private static async Task<Guid> IdAsync(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
}

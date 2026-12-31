using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ZubeClaim.Tests.Support;

/// <summary>Steps around waiting for an insurer. Time passes by moving the history of a request into the past.</summary>
public static class WaitingDesk
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task PassAsync(Guid request, int minutes) =>
        AuthorizationDesk.OwnerAsync($"UPDATE app.authorization_events SET at = at - interval '{minutes} minutes' WHERE authorization_id = '{request}'");

    public static async Task<JsonElement> ClockAsync(SecureClient client, Guid id) => (await AuthorizationDesk.ReadAsync(client, id)).GetProperty("summary").GetProperty("clock");

    public static async Task<HttpStatusCode> TreatedAsync(SecureClient client, Guid id, string reason = "Urgent", DateOnly? on = null)
    {
        using var response = await client.PostAsync($"{AuthorizationDesk.Root}/{id}/treated", new { reason, treatedOn = on ?? Insurer.Today });
        return response.StatusCode;
    }

    public static async Task<(HttpStatusCode Status, bool? Done)> WithdrawAsync(SecureClient client, Guid id, int? version = null)
    {
        version ??= await AuthorizationDesk.VersionAsync(client, id);
        using var response = await client.PostAsync($"{AuthorizationDesk.Root}/{id}/withdraw", new { version, reason = "The plan was entered wrongly." });
        return (response.StatusCode, response.StatusCode is HttpStatusCode.OK ? (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("isWithdrawn").GetBoolean() : null);
    }

    public static async Task<HttpStatusCode> AgreeAsync(SecureClient client, Guid id, bool agreed = true)
    {
        using var response = await client.PostAsync($"{AuthorizationDesk.Root}/{id}/withdraw/answer", new { version = await AuthorizationDesk.VersionAsync(client, id), agreed });
        return response.StatusCode;
    }

    public static async Task<(HttpStatusCode Status, JsonElement File)> UploadAsync(SecureClient client, Guid id, byte[]? content = null, string name = "result.pdf")
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{AuthorizationDesk.Root}/{id}/files?name={Uri.EscapeDataString(name)}") { Content = new ByteArrayContent(content ?? ClaimDesk.Pdf) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.Http.SendAsync(request, Cancel);
        return (response.StatusCode, response.StatusCode is HttpStatusCode.Created ? await response.Content.ReadFromJsonAsync<JsonElement>(Cancel) : default);
    }
}

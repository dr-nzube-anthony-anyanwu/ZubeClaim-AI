using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>A clinic clerk and two insurer reviewers working on claims through the API.</summary>
public sealed class ClaimDesk : IDisposable
{
    public static readonly byte[] Pdf = "%PDF-1.7\nfictional document\n%%EOF"u8.ToArray();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public required Insurer Insurer { get; init; }
    public required SecureClient Reviewer { get; init; }
    public required SecureClient SecondReviewer { get; init; }
    public SecureClient Clerk => Insurer.Clerk;

    public static async Task<ClaimDesk> OpenAsync(ApiFactory factory, Func<Insurer, Task>? addToPlan = null, DateOnly? born = null)
    {
        var insurer = await Insurer.CreateAsync(factory, addToPlan, born);
        var world = new World(factory);
        return new ClaimDesk
        {
            Insurer = insurer,
            Reviewer = (await world.StaffAsync(insurer.Organization, StaffRole.ClaimsReviewer)).Client,
            SecondReviewer = (await world.StaffAsync(insurer.Organization, StaffRole.ClaimsReviewer)).Client,
        };
    }

    public static object Line(string code = "CONSULT", string price = "15000.00", int quantity = 1) =>
        new { serviceCode = code, description = "Fictional service", quantity, unitPrice = price };

    public async Task<Guid> DraftAsync(params object[] lines)
    {
        using var response = await CreateAsync(await CheckAsync(), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        await ExpectAsync(Clerk, $"{id}/content", new { version = 1, note = (string?)null, lines = lines.Length == 0 ? [Line()] : lines });
        return id;
    }

    public async Task<Guid> CheckAsync() => (await Insurer.AnswerAsync()).GetProperty("checkId").GetGuid();

    public async Task<HttpResponseMessage> CreateAsync(Guid check, Guid key, SecureClient? client = null)
    {
        client ??= Clerk;
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/claims") { Content = JsonContent.Create(new { eligibilityCheckId = check }) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", key.ToString());
        return await client.Http.SendAsync(request, Cancel);
    }

    public async Task<Guid> SubmittedAsync(params object[] lines)
    {
        var id = await DraftAsync(lines);
        await ExpectAsync(Clerk, $"{id}/submit", new { revision = 1 });
        return id;
    }

    public async Task<Guid> UnderReviewAsync(params object[] lines)
    {
        var id = await SubmittedAsync(lines);
        await StepAsync(Reviewer, id, "take");
        return id;
    }

    /// <summary>Sends a step with the version the person currently sees.</summary>
    public static async Task StepAsync(SecureClient client, Guid id, string step, HttpStatusCode expected = HttpStatusCode.NoContent) =>
        await ExpectAsync(client, $"{id}/{step}", new { version = await VersionAsync(client, id), message = "A fictional explanation." }, expected);

    public static async Task<HttpResponseMessage> DecideAsync(SecureClient client, Guid id, string reason, string? note, params string[] allowed)
    {
        var claim = await client.JsonAsync($"/api/v1/claims/{id}");
        var lines = claim.GetProperty("revisions").EnumerateArray().Last().GetProperty("lines").EnumerateArray()
            .Select((l, i) => new { lineId = l.GetProperty("id").GetGuid(), allowed = allowed[i] }).ToList();
        return await client.PostAsync($"/api/v1/claims/{id}/decisions", new { version = claim.GetProperty("version").GetInt32(), reason, note, lines });
    }

    public static async Task<string> StateAsync(SecureClient client, Guid id) =>
        (await client.JsonAsync($"/api/v1/claims/{id}")).GetProperty("state").GetString()!;

    public static async Task<int> VersionAsync(SecureClient client, Guid id) =>
        (await client.JsonAsync($"/api/v1/claims/{id}")).GetProperty("version").GetInt32();

    public static async Task ExpectAsync(SecureClient client, string path, object body, HttpStatusCode expected = HttpStatusCode.NoContent)
    {
        using var response = await client.PostAsync("/api/v1/claims/" + path, body);
        Assert.True(response.StatusCode == expected, $"{path}: expected {expected}, got {response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)}");
    }

    public static async Task<HttpResponseMessage> UploadAsync(SecureClient client, Guid id, byte[] content, string name = "report.pdf")
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/claims/{id}/documents?name={Uri.EscapeDataString(name)}") { Content = new ByteArrayContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.Http.SendAsync(request, Cancel);
    }

    public static async Task<JsonElement> UploadedAsync(SecureClient client, Guid id, byte[]? content = null, string name = "report.pdf")
    {
        using var response = await UploadAsync(client, id, content ?? Pdf, name);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    public void Dispose()
    {
        Insurer.Dispose();
        Reviewer.Dispose();
        SecondReviewer.Dispose();
    }
}

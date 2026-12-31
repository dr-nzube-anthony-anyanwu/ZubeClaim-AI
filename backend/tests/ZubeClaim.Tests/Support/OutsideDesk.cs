using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>A clinic that writes down answers of an insurer outside ZubeClaim, and a colleague who checks them.</summary>
public sealed class OutsideDesk : IDisposable
{
    public const string Insurers = "/api/v1/outside-insurers";
    public const string Records = "/api/v1/outside-records";
    public const string InsurerName = "ZC-Fictional Paper Health";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public required Organization Clinic { get; init; }
    public required SecureClient Admin { get; init; }
    public required SecureClient Clerk { get; init; }
    public required SecureClient Colleague { get; init; }
    public Guid InsurerId { get; private set; }

    public static async Task<OutsideDesk> OpenAsync(ApiFactory factory, Organization? clinic = null)
    {
        var world = new World(factory);
        clinic ??= await World.OrganizationAsync(OrganizationType.Provider);
        var desk = new OutsideDesk
        {
            Clinic = clinic,
            Admin = (await world.StaffAsync(clinic, StaffRole.ProviderAdmin)).Client,
            Clerk = (await world.StaffAsync(clinic, StaffRole.ProviderClerk)).Client,
            Colleague = (await world.StaffAsync(clinic, StaffRole.ProviderClerk)).Client,
        };
        desk.InsurerId = (await desk.AddInsurerAsync(InsurerName)).Id;
        Assert.NotEqual(Guid.Empty, desk.InsurerId);
        return desk;
    }

    public async Task<(HttpStatusCode Status, Guid Id)> AddInsurerAsync(string name, SecureClient? client = null)
    {
        using var response = await (client ?? Admin).PostAsync(Insurers, new { name });
        return (response.StatusCode, response.StatusCode is HttpStatusCode.Created ? (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid() : Guid.Empty);
    }

    public async Task<Guid> JsonIdAsync(string name) =>
        (await Admin.JsonAsync(Insurers)).EnumerateArray().Single(i => i.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();

    /// <summary>A complete answer. Each test changes the part it is about.</summary>
    public Dictionary<string, object?> Facts(params (string Name, object? Value)[] changes)
    {
        var facts = new Dictionary<string, object?>
        {
            ["insurerId"] = InsurerId,
            ["patientNumber"] = "F-1024",
            ["initials"] = "a.o.",
            ["serviceDate"] = AuthorizationDesk.Day(Insurer.Today),
            ["answer"] = "Yes",
            ["way"] = "Telephone",
            ["answeredBy"] = "Fictional Agent",
            ["answeredAt"] = DateTimeOffset.UtcNow.AddHours(-2),
            ["reference"] = "PH-77-A",
            ["amount"] = "40000.00",
            ["validUntil"] = AuthorizationDesk.Day(Insurer.Today.AddDays(30)),
            ["services"] = new[] { new { description = "Progressive lens", quantity = 2, eye = "Both" } },
        };
        foreach (var (name, value) in changes)
        {
            facts[name] = value;
        }

        return facts;
    }

    public async Task<(HttpStatusCode Status, Guid Id, string Text)> TryRecordAsync(Dictionary<string, object?> facts, SecureClient? client = null, Guid? key = null)
    {
        client ??= Clerk;
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, Records) { Content = JsonContent.Create(facts) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        using var response = await client.Http.SendAsync(request, Cancel);
        var text = await response.Content.ReadAsStringAsync(Cancel);
        return (response.StatusCode, response.StatusCode is HttpStatusCode.Created ? JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid() : Guid.Empty, text);
    }

    public async Task<Guid> RecordedAsync(params (string Name, object? Value)[] changes)
    {
        var (status, id, text) = await TryRecordAsync(Facts(changes));
        Assert.True(status is HttpStatusCode.Created, text);
        return id;
    }

    public static Task<JsonElement> ReadAsync(SecureClient client, Guid id) => client.JsonAsync($"{Records}/{id}");
    public static async Task<string> StateAsync(SecureClient client, Guid id) => (await ReadAsync(client, id)).GetProperty("summary").GetProperty("state").GetString()!;
    public static async Task<int> VersionAsync(SecureClient client, Guid id) => (await ReadAsync(client, id)).GetProperty("version").GetInt32();

    public static async Task<HttpStatusCode> CheckAsync(SecureClient client, Guid id, string how, string? spokeTo = null, DateTimeOffset? spokeAt = null, int? version = null)
    {
        using var response = await client.PostAsync($"{Records}/{id}/check", new { version = version ?? await VersionAsync(client, id), how, spokeTo, spokeAt });
        return response.StatusCode;
    }

    public static async Task<HttpStatusCode> SayAsync(SecureClient client, Guid id, string step, string reason = "Something does not fit.", int? version = null)
    {
        using var response = await client.PostAsync($"{Records}/{id}/{step}", new { version = version ?? await VersionAsync(client, id), reason });
        return response.StatusCode;
    }

    public static async Task<(HttpStatusCode Status, JsonElement File)> UploadAsync(SecureClient client, Guid id, byte[]? content = null, string name = "letter.pdf")
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Records}/{id}/files?name={Uri.EscapeDataString(name)}") { Content = new ByteArrayContent(content ?? ClaimDesk.Pdf) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.Http.SendAsync(request, Cancel);
        return (response.StatusCode, response.StatusCode is HttpStatusCode.Created ? await response.Content.ReadFromJsonAsync<JsonElement>(Cancel) : default);
    }

    public void Dispose()
    {
        Admin.Dispose();
        Clerk.Dispose();
        Colleague.Dispose();
    }
}

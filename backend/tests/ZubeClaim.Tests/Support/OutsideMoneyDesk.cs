using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Outside;

namespace ZubeClaim.Tests.Support;

/// <summary>Bills to insurers outside ZubeClaim and the money for them, through the API.</summary>
public static class OutsideMoneyDesk
{
    public const string Root = MoneyDesk.Root + "/outside";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> BillAsync(SecureClient client, Guid record, string amount, DateOnly? day = null, Guid? key = null) =>
        SendAsync(client, "bills", new { recordId = record, amount, sentOn = day ?? Insurer.Today }, key);

    public static async Task<Guid> BilledAsync(SecureClient client, Guid record, string amount, DateOnly? day = null)
    {
        using var response = await BillAsync(client, record, amount, day);
        return await IdAsync(response);
    }

    public static Task<HttpResponseMessage> NoteAsync(SecureClient client, Guid insurer, string amount, string? reference, DateOnly? day = null, Guid? key = null, bool isAnother = false,
        params (Guid Bill, string Amount)[] bills) =>
        SendAsync(client, "received", new
        {
            insurerId = insurer, amount, arrivedOn = day ?? Insurer.Today, way = "BankTransfer", reference, bills = bills.Select(b => new { billId = b.Bill, amount = b.Amount }), isAnother,
        }, key);

    public static async Task<Guid> NotedAsync(SecureClient client, Guid insurer, string amount, string? reference, DateOnly? day = null, params (Guid Bill, string Amount)[] bills)
    {
        using var response = await NoteAsync(client, insurer, amount, reference, day, bills: bills);
        return await IdAsync(response);
    }

    public static async Task<(HttpStatusCode Status, string Text)> TakeBackAsync(SecureClient client, string what, Guid id, string reason = "Typed by mistake.")
    {
        using var response = await client.PostAsync($"{Root}/{what}/{id}/take-back", new { reason });
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
    }

    public static async Task<(int Bills, string? Amount)> OpenAsync(SecureClient client)
    {
        var found = await client.JsonAsync(Root);
        return (found.GetProperty("bills").GetInt32(), found.GetProperty("amount").GetString());
    }

    /// <summary>Null: nothing is open or different, and nothing waits for a bill.</summary>
    public static async Task<JsonElement?> RecordAsync(SecureClient client, Guid record) =>
        (await client.JsonAsync($"{Root}/records")).EnumerateArray().Where(r => r.GetProperty("recordId").GetGuid() == record).Select(r => (JsonElement?)r).SingleOrDefault();

    public static async Task<(string? Kind, string? Amount, string? Since)?> DifferenceAsync(SecureClient client, Guid record) =>
        await RecordAsync(client, record) is { } found && found.GetProperty("bill").GetProperty("difference") is { ValueKind: JsonValueKind.Object } d
            ? (d.GetProperty("kind").GetString(), d.GetProperty("amount").GetString(), d.GetProperty("since").GetString()) : null;

    /// <summary>An answer from some days ago. The API takes only the last 90 days, so it is written directly, as in the demo data.</summary>
    public static async Task<Guid> PastAsync(OutsideDesk desk, Guid clerk, int daysAgo, decimal amount)
    {
        var moment = DateTimeOffset.UtcNow.AddDays(-daysAgo);
        await using var database = World.SetupDatabase();
        await using var transaction = await database.Database.BeginTransactionAsync(Cancel);
        await database.Database.ExecuteSqlAsync($"SELECT set_config('app.user_id', {clerk.ToString()}, true), set_config('app.org_id', {desk.Clinic.Id.ToString()}, true)", Cancel);
        var insurer = await database.OutsideInsurers.SingleAsync(i => i.Id == desk.InsurerId, Cancel);
        var day = Insurer.Today.AddDays(-daysAgo);
        var record = OutsideRecord.Create(insurer, Guid.NewGuid(), new OutsideFacts("F-7", "A.O.", day, OutsideAnswer.Yes, OutsideWay.Telephone, "Fictional Agent", moment.AddMinutes(-5), null, amount, day.AddDays(30)), 1, clerk, moment);
        database.Add(record);
        await database.SaveChangesAsync(Cancel);
        database.Add(OutsideService.Create(record.Id, 1, "Fictional service", 1, EyeSide.NotStated, moment));
        await database.SaveChangesAsync(Cancel);
        await transaction.CommitAsync(Cancel);
        return record.Id;
    }

    private static async Task<HttpResponseMessage> SendAsync(SecureClient client, string what, object body, Guid? key)
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Root}/{what}") { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return await client.Http.SendAsync(request, Cancel);
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode is HttpStatusCode.Created, text);
        return JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid();
    }
}

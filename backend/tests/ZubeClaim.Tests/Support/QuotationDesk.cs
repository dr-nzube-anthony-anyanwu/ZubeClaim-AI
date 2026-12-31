using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ZubeClaim.Tests.Support;

/// <summary>Estimates through the API.</summary>
public static class QuotationDesk
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static string Root(Guid visit) => $"{VisitDesk.Root}/{visit}/quotations";

    public static async Task<HttpStatusCode> TryAsync(SecureClient client, Guid visit, int? version = null, params VisitDesk.Line[] other)
    {
        version ??= (await VisitDesk.ReadAsync(client, visit)).GetProperty("version").GetInt32();
        using var response = await client.PostAsync(Root(visit), new
        {
            version, other = other.Length == 0 ? null : other.Select(l => new { serviceCode = l.Code, quantity = l.Quantity, unitPrice = l.Price, eye = l.Eye }),
        });
        return response.StatusCode;
    }

    /// <summary>Makes one and returns it as the clinic sees it.</summary>
    public static async Task<JsonElement> MadeAsync(SecureClient client, Guid visit, params VisitDesk.Line[] other)
    {
        Assert.Equal(HttpStatusCode.Created, await TryAsync(client, visit, null, other));
        return (await ListAsync(client, visit))[0];
    }

    public static Task<JsonElement> ListAsync(SecureClient client, Guid visit) => client.JsonAsync(Root(visit));

    public static async Task<HttpStatusCode> ChooseAsync(SecureClient client, Guid visit, JsonElement quotation, int option)
    {
        using var response = await client.PostAsync($"{Root(visit)}/{quotation.GetProperty("id").GetGuid()}/choose", new { option });
        return response.StatusCode;
    }

    public static JsonElement Option(JsonElement quotation, int number) => quotation.GetProperty("options").EnumerateArray().Single(o => o.GetProperty("number").GetInt32() == number);

    public static (string? Patient, string? Insurer, string? IfAgreed) Money(JsonElement quotation, int option = 1)
    {
        var o = Option(quotation, option);
        return (o.GetProperty("patientPays").GetString(), o.GetProperty("insurerPays").GetString(), o.GetProperty("patientPaysIfAgreed").GetString());
    }

    public static async Task<List<(string Kind, bool Stops, string Codes)>> ReadinessAsync(SecureClient client, Guid claim) =>
        [.. (await client.JsonAsync($"/api/v1/claims/{claim}/readiness")).EnumerateArray().Select(i => (i.GetProperty("kind").GetString()!, i.GetProperty("stops").GetBoolean(),
            string.Join(',', i.GetProperty("codes").EnumerateArray().Select(c => c.GetString()))))];
}

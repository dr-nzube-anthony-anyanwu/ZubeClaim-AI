using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Infrastructure.Intelligence;

public sealed class IntelligenceOptions
{
    public string Url { get; set; } = string.Empty;

    /// <summary>The secret shared with the reading service. Without it documents simply wait.</summary>
    public string? Key { get; set; }
}

public sealed class IntelligenceOptionsValidator : IValidateOptions<IntelligenceOptions>
{
    public ValidateOptionsResult Validate(string? name, IntelligenceOptions options) =>
        Uri.TryCreate(options.Url, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttp && address.Host == "127.0.0.1"
            ? ValidateOptionsResult.Success // unencrypted, so it may never leave this computer
            : ValidateOptionsResult.Fail("Setting 'Intelligence:Url' must start with http://127.0.0.1.");
}

/// <summary>
/// Talks to the reading service and trusts nothing it says: every answer is checked for form and size before use.
/// An answer in a wrong form counts as "not readable"; no answer means the document waits.
/// </summary>
public sealed partial class HttpDocumentReader(HttpClient http, IOptions<IntelligenceOptions> options, ILogger<HttpDocumentReader> logger) : IDocumentReader
{
    private const int LongestText = 200;
    private const int MostValues = 60;

    private sealed record FieldAnswer(string Name, string Status, string? Value, int? Page, string? Quote, double? Confidence);
    private sealed record ItemAnswer(string Code, int Quantity, string Amount, int Page, string Quote, double Confidence);
    private sealed record ReadAnswer(string ReaderVersion, string Status, int Pages, bool UsedOcr, IReadOnlyList<FieldAnswer> Fields, IReadOnlyList<ItemAnswer> Items);
    private sealed record ScoreAnswer(string ModelVersion, double Score, bool StandsOut, IReadOnlyList<JsonElement> Contributions);

    public async Task<Reading?> ReadAsync(byte[] content, CancellationToken cancellationToken)
    {
        using var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await AskAsync<ReadAnswer>("/v1/read", body, cancellationToken) switch
        {
            (true, var answer) => Accept(answer) ?? new Reading(ReadingStatus.Unreadable, 0, false, "rejected", []),
            _ => null,
        };
    }

    public async Task<LearnedScore?> ScoreAsync(HintFeatures features, CancellationToken cancellationToken)
    {
        using var body = JsonContent.Create(new
        {
            schemaVersion = 1,
            features.PriceRatio,
            features.ShareOfApprovalLimit,
            features.SameServiceLast30Days,
            features.MemberClaimsLast30Days,
            features.ClinicMemberClaimsLast7Days,
            features.DaysSinceSameService,
            features.SameDaySameService,
            features.Lines,
            features.LargestQuantity,
        });
        var (_, answer) = await AskAsync<ScoreAnswer>("/v1/score", body, cancellationToken);
        if (answer is not { ModelVersion.Length: > 0 and <= 40, Score: >= 0 and <= 1, Contributions: not null })
        {
            return null;
        }

        var reasons = answer.Contributions.Take(20)
            .Select(c => (Name: c.TryGetProperty("feature", out var f) ? f.GetString() : null, Value: c.TryGetProperty("share", out var s) && s.TryGetDouble(out var d) ? d : 0))
            .Where(c => c.Value > 0 && typeof(HintFeatures).GetProperties().Any(p => p.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(c => c.Value).Take(3).Select(c => c.Name!).ToList();
        return new LearnedScore(answer.ModelVersion, answer.Score, answer.StandsOut, reasons);
    }

    /// <summary>Checks the form of every value. One wrong value rejects the whole answer.</summary>
    private static Reading? Accept(ReadAnswer? answer)
    {
        if (answer is not { ReaderVersion.Length: > 0 and <= 40, Pages: >= 0 and <= 50, Fields: not null, Items: not null }
            || !Enum.TryParse<ReadingStatus>(answer.Status, out var status) || !Enum.IsDefined(status) || answer.Fields.Count + answer.Items.Count > MostValues)
        {
            return null;
        }

        List<ReadValue> values = [];
        foreach (var field in answer.Fields)
        {
            if (!Enum.TryParse<ValueName>(field.Name, out var name) || name is ValueName.Item || !Enum.IsDefined(name)
                || !Enum.TryParse<ValueStatus>(field.Status, out var found) || !Enum.IsDefined(found) || values.Any(v => v.Name == name))
            {
                return null;
            }

            if (found is not ValueStatus.Found)
            {
                values.Add(new ReadValue(name, found, null, null, null, null));
                continue;
            }

            if (!IsEvidence(field.Page, field.Quote, field.Confidence, answer.Pages) || !HasForm(name, field.Value))
            {
                return null;
            }

            values.Add(new ReadValue(name, found, field.Value, field.Page, field.Quote, field.Confidence));
        }

        foreach (var item in answer.Items)
        {
            if (!IsEvidence(item.Page, item.Quote, item.Confidence, answer.Pages) || !HasForm(ValueName.Total, item.Amount)
                || item.Code is not { Length: >= 2 and <= 30 } || item.Quantity is < 1 or > 1000 || !item.Quote.Contains(item.Code, StringComparison.Ordinal))
            {
                return null;
            }

            values.Add(new ReadValue(ValueName.Item, ValueStatus.Found, item.Amount, item.Page, item.Quote, item.Confidence, item.Code, item.Quantity));
        }

        return new Reading(status, answer.Pages, answer.UsedOcr, answer.ReaderVersion, values);
    }

    private static bool IsEvidence(int? page, string? quote, double? confidence, int pages) =>
        page >= 1 && page <= pages && quote is { Length: > 0 and <= LongestText } && !quote.Any(char.IsControl) && confidence is >= 0 and <= 1;

    private static bool HasForm(ValueName name, string? value) => value is { Length: > 0 and <= LongestText } && !value.Any(char.IsControl) && name switch
    {
        ValueName.ServiceDate => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        ValueName.Total => decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) && amount is >= 0 and < 10_000_000_000_000m,
        _ => true,
    };

    private async Task<(bool Answered, T? Answer)> AskAsync<T>(string path, HttpContent body, CancellationToken cancellationToken) where T : class
    {
        if (string.IsNullOrEmpty(options.Value.Key))
        {
            return (false, null);
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.Value.Url), path)) { Content = body };
            request.Headers.Add("X-Zubeclaim-Key", options.Value.Key);
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.OK)
            {
                return (true, await response.Content.ReadFromJsonAsync<T>(cancellationToken));
            }

            LogUnavailable(logger, ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
            return (response.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnsupportedMediaType, null);
        }
        catch (JsonException)
        {
            LogUnavailable(logger, "WrongForm");
            return (true, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, ex.GetType().Name);
            return (false, null);
        }
    }

    [LoggerMessage(EventId = 2301, Level = LogLevel.Warning, Message = "The reading service gave no usable answer: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);
}

using System.Globalization;

namespace ZubeClaim.Domain.Intelligence;

public enum ReadingStatus
{
    Read,
    NothingFound,
    Unreadable,
    Locked,
    TooManyPages,
    TooLarge,
    TookTooLong,
}

public enum ValueName
{
    ClinicName,
    MemberNumber,
    ServiceDate,
    Total,
    Item,
}

public enum ValueStatus
{
    Found,
    NotFound,

    /// <summary>The document says two different things. A person must look.</summary>
    Unclear,
}

/// <summary>One value as the document states it, with the page and the exact words. For an item, Value is its amount.</summary>
public sealed record ReadValue(ValueName Name, ValueStatus Status, string? Value, int? Page, string? Quote, double? Confidence,
    string? Code = null, int? Quantity = null);

public sealed record Reading(ReadingStatus Status, int Pages, bool UsedOcr, string ReaderVersion, IReadOnlyList<ReadValue> Values);

public enum Agreement
{
    Same,
    Differs,
    NotInDocument,
}

public sealed record ClaimedValues(string Clinic, string MemberNumber, DateOnly ServiceDate, decimal Total, IReadOnlyList<HintItem> Items);

/// <summary>Compares what a document says with what the claim says. Missing or unclear values are never counted as a difference.</summary>
public static class DocumentComparison
{
    public static Agreement Compare(ReadValue read, ClaimedValues claimed)
    {
        if (read.Status is not ValueStatus.Found || read.Value is null)
        {
            return Agreement.NotInDocument;
        }

        var same = read.Name switch
        {
            ValueName.ClinicName => Plain(read.Value) == Plain(claimed.Clinic),
            ValueName.MemberNumber => Plain(read.Value) == Plain(claimed.MemberNumber),
            ValueName.ServiceDate => read.Value == claimed.ServiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ValueName.Total => Amount(read.Value) == claimed.Total,
            _ => claimed.Items.Any(i => i.Code == read.Code && i.Quantity == read.Quantity && i.UnitPrice * i.Quantity == Amount(read.Value)),
        };
        return same ? Agreement.Same : Agreement.Differs;
    }

    /// <summary>Another person or a higher claim than the bill is serious; anything else is only worth a look.</summary>
    public static FoundHint? Hint(Reading reading, ClaimedValues claimed)
    {
        if (reading.Status is not ReadingStatus.Read)
        {
            return new FoundHint(HintKind.DocumentNotReadable, HintStrength.Notice, Detail: reading.Status.ToString());
        }

        var differing = reading.Values.Where(v => Compare(v, claimed) is Agreement.Differs).ToList();
        if (differing.Count == 0)
        {
            return null;
        }

        // Words read from a picture can be misread, so they alone never make a strong hint.
        var strong = differing.Any(v => v.Confidence >= 0.9 && !reading.UsedOcr
            && (v.Name is ValueName.MemberNumber || (v.Name is ValueName.Total && Amount(v.Value!) < claimed.Total)));
        return new FoundHint(HintKind.DocumentDiffers, strong ? HintStrength.Strong : HintStrength.Notice,
            Detail: string.Join(",", differing.Select(v => v.Name).Distinct()));
    }

    private static decimal? Amount(string text) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToUpperInvariant();
}

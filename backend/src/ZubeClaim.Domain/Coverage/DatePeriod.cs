namespace ZubeClaim.Domain.Coverage;

/// <summary>Whole days, first and last both included. An empty end means "until further notice".</summary>
public readonly record struct DatePeriod(DateOnly StartsOn, DateOnly? EndsOn)
{
    public static DatePeriod Create(DateOnly startsOn, DateOnly? endsOn) =>
        endsOn is { } end && end < startsOn
            ? throw new DomainRuleException("The end date cannot be before the start date.")
            : new DatePeriod(startsOn, endsOn);

    public bool Includes(DateOnly date) => date >= StartsOn && (EndsOn is null || date <= EndsOn);

    public bool Includes(DatePeriod other) =>
        other.StartsOn >= StartsOn && (EndsOn is null || (other.EndsOn is { } end && end <= EndsOn));
}

public static class BusinessCalendar
{
    private static readonly TimeZoneInfo Lagos = TimeZoneInfo.FindSystemTimeZoneById("Africa/Lagos");

    /// <summary>Coverage follows the calendar date in Nigeria, not the server's.</summary>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Lagos).DateTime);
}

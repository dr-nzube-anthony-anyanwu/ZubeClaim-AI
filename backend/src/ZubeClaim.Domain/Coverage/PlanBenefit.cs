namespace ZubeClaim.Domain.Coverage;

/// <summary>What a service is, in eye care words. It sorts and explains; it changes no amount.</summary>
public enum ServiceCategory
{
    Consultation,
    Refraction,
    Lenses,
    Frames,
    ContactLenses,
    Medication,
    Investigation,
    Procedure,
    Other,
}

/// <summary>
/// A group of services that share limits, such as "Glasses". The money limit is the insurer's part within one plan version.
/// "How often" counts pieces by the date of service, also across plan renewals at the same insurer, by the benefit's code.
/// </summary>
public sealed class PlanBenefit
{
    private PlanBenefit() { }

    public Guid Id { get; private set; }
    public Guid PlanVersionId { get; private set; }
    public Guid InsurerId { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public decimal? AmountLimit { get; private set; }
    public int? Times { get; private set; }
    public int? EveryMonths { get; private set; }
    public string? Exclusions { get; private set; }

    public static PlanBenefit Create(PlanVersion version, string code, string name, decimal? amountLimit, int? times, int? everyMonths,
        string? exclusions, DateTimeOffset now)
    {
        version.RequireDraft();
        if (times.HasValue != everyMonths.HasValue)
        {
            throw new DomainRuleException("Give both: how many pieces, and in how many months.");
        }

        if (times is < 1 or > 100 || everyMonths is < 1 or > 60)
        {
            throw new DomainRuleException("Use 1 to 100 pieces in 1 to 60 months.");
        }

        return new PlanBenefit
        {
            Id = Guid.CreateVersion7(now),
            PlanVersionId = version.Id,
            InsurerId = version.InsurerId,
            Code = ServiceCode.Require(code),
            Name = PlainText.Require(name, "benefit's name", 80),
            AmountLimit = amountLimit is { } limit ? Naira.Require(limit, "limit") : null,
            Times = times,
            EveryMonths = everyMonths,
            Exclusions = string.IsNullOrWhiteSpace(exclusions) ? null : PlainText.Require(exclusions, "exclusion", 200),
        };
    }
}

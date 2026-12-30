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

/// <summary>How a benefit counts "how often".</summary>
public enum BenefitCounting
{
    Pieces,

    /// <summary>Pairs of glasses: one frame and two lenses each, added up over all claims and clinics (ADR-036).</summary>
    Pairs,
}

/// <summary>What a service is within a pair of glasses. A mark for counting, never a prescription.</summary>
public enum GlassesPart
{
    None,
    Frame,
    Lens,

    /// <summary>One frame and two lenses, sold as one item.</summary>
    CompleteGlasses,

    /// <summary>A coating or tint. It uses money but no part of a pair, and only together with a lens.</summary>
    Extra,
}

public static class GlassesParts
{
    public const int LensesPerPair = 2;

    public static (int Frames, int Lenses) Contains(this GlassesPart part) => part switch
    {
        GlassesPart.Frame => (1, 0),
        GlassesPart.Lens => (0, 1),
        GlassesPart.CompleteGlasses => (1, LensesPerPair),
        _ => (0, 0),
    };
}

/// <summary>What the insurer chooses beyond the simple limits. Everything empty means: exactly as before.</summary>
public sealed record BenefitRules(BenefitCounting Counting = BenefitCounting.Pieces, int? MoneyMonths = null, PlanBenefit? Larger = null,
    bool IsLarger = false, bool ContinuesEarlierUse = false, IReadOnlyList<string>? Continues = null);

/// <summary>
/// A group of services that share limits, such as "Glasses". The money limit is the insurer's part within one plan version,
/// or within a number of months that runs on across renewals.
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
    public BenefitCounting Counting { get; private set; }

    /// <summary>Empty: the money starts again with each plan version.</summary>
    public int? MoneyMonths { get; private set; }

    /// <summary>A limit above this one, such as "Eye care" above "Glasses". Only one level.</summary>
    public Guid? LargerId { get; private set; }
    public bool IsLarger { get; private set; }

    /// <summary>A new larger limit starts counting on this day. Care before it was decided without this limit.</summary>
    public DateOnly? CountsFrom { get; private set; }

    /// <summary>Codes of earlier benefits whose use counts here, so that a new name does not start the limit again.</summary>
    public string[] Continues { get; private set; } = [];

    public static PlanBenefit Create(PlanVersion version, string code, string name, decimal? amountLimit, int? times, int? everyMonths,
        string? exclusions, DateTimeOffset now, BenefitRules? rules = null)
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

        rules ??= new BenefitRules();
        if (rules.MoneyMonths is < 1 or > 60 || (rules.MoneyMonths is not null && amountLimit is null))
        {
            throw new DomainRuleException("A period for the money needs a money limit, and 1 to 60 months.");
        }

        if (rules.Counting is BenefitCounting.Pairs && times is null)
        {
            throw new DomainRuleException("Say how many pairs of glasses, and in how many months.");
        }

        if (rules.IsLarger && (amountLimit is null || times is not null || rules.Larger is not null))
        {
            throw new DomainRuleException("A larger limit counts money only, and has no other limit above it.");
        }

        if (rules.ContinuesEarlierUse && !rules.IsLarger)
        {
            throw new DomainRuleException("Only a larger limit needs to say whether it continues.");
        }

        if (rules.Larger is { } larger && (larger.PlanVersionId != version.Id || !larger.IsLarger))
        {
            throw new DomainRuleException("Choose a larger limit of the same plan version.");
        }

        var ownCode = ServiceCode.Require(code);
        var continues = (rules.Continues ?? []).Select(ServiceCode.Require).Where(c => c != ownCode).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (continues.Length > 20)
        {
            throw new DomainRuleException("A benefit can continue at most 20 earlier ones.");
        }

        return new PlanBenefit
        {
            Id = Guid.CreateVersion7(now),
            PlanVersionId = version.Id,
            InsurerId = version.InsurerId,
            Code = ownCode,
            Name = PlainText.Require(name, "benefit's name", 80),
            AmountLimit = amountLimit is { } limit ? Naira.Require(limit, "limit") : null,
            Times = times,
            EveryMonths = everyMonths,
            Exclusions = string.IsNullOrWhiteSpace(exclusions) ? null : PlainText.Require(exclusions, "exclusion", 200),
            Counting = rules.Counting,
            MoneyMonths = rules.MoneyMonths,
            LargerId = rules.Larger?.Id,
            IsLarger = rules.IsLarger,
            CountsFrom = rules.IsLarger && !rules.ContinuesEarlierUse ? version.StartsOn : null,
            Continues = continues,
        };
    }

    /// <summary>The same limit in a new version of the plan. A larger limit keeps the day it started.</summary>
    public PlanBenefit CopyTo(PlanVersion version, PlanBenefit? larger, DateTimeOffset now)
    {
        var copy = Create(version, Code, Name, AmountLimit, Times, EveryMonths, Exclusions, now,
            new BenefitRules(Counting, MoneyMonths, larger, IsLarger, IsLarger && CountsFrom is null, Continues));
        copy.CountsFrom = CountsFrom;
        return copy;
    }

    public bool Counts(string earlierCode) => Code == earlierCode || Continues.Contains(earlierCode);
}

/// <summary>
/// Finds earlier use that a new version would forget. A new name or another grouping must not start a limit again by accident (TR-82).
/// </summary>
public static class RenewalCheck
{
    public static IReadOnlyList<string> Forgotten(IReadOnlyList<PlanBenefit> before, IReadOnlyList<PlanService> servicesBefore,
        IReadOnlyList<PlanBenefit> after, IReadOnlyList<PlanService> servicesAfter)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var old in before)
        {
            string[] codes = [old.Code, .. old.Continues];
            var next = after.Where(a => a.Counts(old.Code)).ToList();
            if (next.Count == 0)
            {
                found.Add($"Earlier use of \"{old.Name}\" would not count any more.");
            }

            foreach (var benefit in next)
            {
                if (codes.Any(c => !benefit.Counts(c)))
                {
                    found.Add($"\"{benefit.Name}\" would forget use from before \"{old.Name}\".");
                }

                // A larger limit that begins later is a restart, even if the name stayed.
                if (benefit.CountsFrom is { } from && (old.CountsFrom is null || from > old.CountsFrom))
                {
                    found.Add($"\"{benefit.Name}\" would start again on {from:yyyy-MM-dd}.");
                }
            }
        }

        var oldById = before.ToDictionary(b => b.Id);
        var newById = after.ToDictionary(b => b.Id);
        var services = servicesAfter.ToDictionary(s => s.Code);
        foreach (var service in servicesBefore.Where(s => s.BenefitId is not null))
        {
            var old = oldById[service.BenefitId!.Value];
            if (services.TryGetValue(service.Code, out var now) && !(now.BenefitId is { } id && newById[id].Counts(old.Code)))
            {
                found.Add($"{service.Code} would leave \"{old.Name}\", so its earlier use would not count.");
            }
        }

        return [.. found];
    }
}

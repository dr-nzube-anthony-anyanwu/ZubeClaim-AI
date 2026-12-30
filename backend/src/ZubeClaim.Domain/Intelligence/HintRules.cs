using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Intelligence;

public enum HintKind
{
    SameBillTwice,
    SimilarBill,
    PriceFarAbovePlan,
    ManyVisits,
    JustBelowSecondApproval,
    SplitBill,
    DocumentDiffers,
    DocumentNotReadable,

    /// <summary>Two lines may be the same thing: both eyes and one eye, or complete glasses and their parts.</summary>
    MayOverlap,

    /// <summary>From the learned model. Always weak, because it only knows made-up claims.</summary>
    UnusualPattern,
}

public enum HintStrength
{
    Notice,

    /// <summary>A reviewer must look and answer before deciding.</summary>
    Strong,
}

public sealed record HintItem(string Code, int Quantity, decimal UnitPrice, decimal? PlanPrice,
    EyeSide Eye = EyeSide.NotStated, GlassesPart Part = GlassesPart.None);

/// <summary>Expected is what the insurer would pay if everything were approved as sent.</summary>
public sealed record HintClaim(Guid Id, string Clinic, DateOnly Day, decimal Expected, IReadOnlyList<HintItem> Items)
{
    public decimal Total => Items.Sum(i => i.UnitPrice * i.Quantity);
    public decimal PriceRatio => Items.Where(i => i.PlanPrice > 0).Select(i => i.UnitPrice / i.PlanPrice!.Value).DefaultIfEmpty().Max();
    /// <summary>For the learned model, which was trained without eyes.</summary>
    public bool SharesServiceWith(HintClaim other) => Items.Any(i => other.Items.Any(o => o.Code == i.Code));

    /// <summary>The same service, unless one was for the right eye and the other for the left.</summary>
    public bool RepeatsServiceOf(HintClaim other) => Items.Any(i => other.Items.Any(o => o.Code == i.Code && o.Eye.Overlaps(i.Eye)));
}

public sealed record FoundHint(HintKind Kind, HintStrength Strength, Guid? RelatedClaim = null, string? Detail = null);

/// <summary>The numbers the learned model may see. No name, number or date leaves with them.</summary>
public sealed record HintFeatures(double PriceRatio, double ShareOfApprovalLimit, int SameServiceLast30Days, int MemberClaimsLast30Days,
    int ClinicMemberClaimsLast7Days, int DaysSinceSameService, int SameDaySameService, int Lines, int LargestQuantity);

/// <summary>
/// Clear rules that point at things worth a closer look. A hint is never proof and never changes a claim (ADR-027).
/// The same rules exist in Python for the evaluation; ai-services/contract/hint-cases.json keeps both equal.
/// </summary>
public static class HintRules
{
    public const string Version = "hints-2";

    /// <summary>Earlier: the member's other claims at this insurer, from 30 days before up to the same day, without refused ones.</summary>
    public static IReadOnlyList<FoundHint> Find(HintClaim claim, IReadOnlyList<HintClaim> earlier, decimal secondApprovalAbove)
    {
        List<FoundHint> found = [];
        var twice = earlier.FirstOrDefault(o => o.Clinic == claim.Clinic && o.Day == claim.Day && claim.RepeatsServiceOf(o));
        var similar = earlier.FirstOrDefault(o => claim.RepeatsServiceOf(o) && (o.Day == claim.Day ||
            (o.Clinic == claim.Clinic && Days(claim, o) == 1 && o.Total == claim.Total)));
        if (twice is not null)
        {
            found.Add(new FoundHint(HintKind.SameBillTwice, HintStrength.Strong, twice.Id));
        }
        else if (similar is not null)
        {
            found.Add(new FoundHint(HintKind.SimilarBill, HintStrength.Notice, similar.Id));
        }

        if (claim.PriceRatio >= 1.7m)
        {
            found.Add(new FoundHint(HintKind.PriceFarAbovePlan, claim.PriceRatio >= 2 ? HintStrength.Strong : HintStrength.Notice));
        }

        if (earlier.Count >= 8)
        {
            found.Add(new FoundHint(HintKind.ManyVisits, HintStrength.Notice));
        }

        if (claim.Expected >= secondApprovalAbove * 0.9m && claim.Expected <= secondApprovalAbove)
        {
            found.Add(new FoundHint(HintKind.JustBelowSecondApproval, HintStrength.Notice));
        }

        var near = earlier.Where(o => o.Clinic == claim.Clinic && Days(claim, o) <= 7).ToList();
        if (near.Count > 0 && claim.Expected <= secondApprovalAbove && claim.Expected + near.Sum(o => o.Expected) > secondApprovalAbove)
        {
            found.Add(new FoundHint(HintKind.SplitBill, HintStrength.Strong, near[^1].Id));
        }

        if (MayOverlap(claim, [.. earlier.Where(o => o.Day == claim.Day)]))
        {
            found.Add(new FoundHint(HintKind.MayOverlap, HintStrength.Strong));
        }

        return found;
    }

    /// <summary>Within one claim, or together with others of the same day. Two people may have good reasons, so a person looks.</summary>
    private static bool MayOverlap(HintClaim claim, IReadOnlyList<HintClaim> sameDay)
    {
        var lines = claim.Items;
        var eyes = lines.Where((one, i) => one.Eye.IsNamed() && lines.Skip(i + 1).Any(o => o.Code == one.Code && o.Eye.IsNamed() && o.Eye.Overlaps(one.Eye))).Any();
        HintItem[] all = [.. lines, .. sameDay.SelectMany(o => o.Items)];
        bool Has(IEnumerable<HintItem> some, bool complete) => some.Any(i => complete ? i.Part is GlassesPart.CompleteGlasses : i.Part is GlassesPart.Frame or GlassesPart.Lens);
        return eyes || (Has(lines, true) && Has(all, false)) || (Has(lines, false) && Has(all, true));
    }

    public static HintFeatures Measure(HintClaim claim, IReadOnlyList<HintClaim> earlier, decimal secondApprovalAbove)
    {
        var same = earlier.Where(claim.SharesServiceWith).ToList();
        return new HintFeatures((double)claim.PriceRatio, secondApprovalAbove == 0 ? 0 : (double)(claim.Expected / secondApprovalAbove), same.Count, earlier.Count,
            earlier.Count(o => o.Clinic == claim.Clinic && Days(claim, o) <= 7), same.Select(o => Days(claim, o)).DefaultIfEmpty(90).Min(),
            same.Count(o => o.Day == claim.Day), claim.Items.Count, claim.Items.Max(i => i.Quantity));
    }

    private static int Days(HintClaim claim, HintClaim other) => claim.Day.DayNumber - other.Day.DayNumber;
}

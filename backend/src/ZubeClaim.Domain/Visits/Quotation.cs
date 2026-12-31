using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Visits;

/// <summary>
/// What a service would cost the patient. Without the insurer's yes, a service that needs one counts as paid by the patient;
/// the second amount says what the insurer would pay once it agrees.
/// </summary>
public sealed record EstimatedLine(IPricedLine Line, CoverageReason Finding, decimal Allowed, decimal InsurerPays, decimal InsurerPaysIfAgreed)
{
    public decimal PatientPays => Line.Amount - InsurerPays;
}

/// <summary>The calculation of claims, asked before the claim exists. The yearly limit comes last, as in a decision.</summary>
public static class Estimate
{
    public static IReadOnlyList<EstimatedLine> Work(IReadOnlyList<(IPricedLine Line, CoverageFacts Facts)> lines, decimal yearlyLeft, DateOnly serviceDate)
    {
        var now = Share(lines, yearlyLeft, serviceDate);
        var agreed = lines.Any(l => l.Facts.Service is { AuthorizationMissing: true })
            ? Share([.. lines.Select(l => (l.Line, l.Facts.Service is { } s ? l.Facts with { Service = s with { AuthorizationMissing = false } } : l.Facts))], yearlyLeft, serviceDate)
            : now;
        return [.. lines.Select((l, i) => new EstimatedLine(l.Line, now[i].Finding, now[i].Allowed, now[i].Insurer, agreed[i].Insurer))];
    }

    private static List<(CoverageReason Finding, decimal Allowed, decimal Insurer)> Share(IReadOnlyList<(IPricedLine Line, CoverageFacts Facts)> lines, decimal yearlyLeft, DateOnly serviceDate)
    {
        var worked = LineAllowance.WorkAll(lines, serviceDate);
        var result = new (CoverageReason, decimal, decimal)[worked.Count];
        var left = Math.Max(yearlyLeft, 0m);
        // The same order in which the calculation gives money away: extras after everything else.
        foreach (var i in Enumerable.Range(0, worked.Count).OrderBy(i => worked[i].Part is GlassesPart.Extra))
        {
            var line = worked[i];
            var allowed = Naira.MostWithin(line.Suggested, left, line.Share);
            var insurer = Naira.Split(allowed, line.Share).Insurer;
            left -= insurer;
            var finding = line.Finding is not CoverageReason.None || allowed > 0 || line.Line.Amount == 0 ? line.Finding
                : line.Suggested > 0 ? CoverageReason.YearlyLimitUsedUp : CoverageReason.BenefitUsedUp;
            result[i] = (finding, allowed, insurer);
        }

        return [.. result];
    }
}

/// <summary>
/// An estimate for the patient, never a promise: it sets nothing aside, changes no claim and no calculation reads it (ADR-041).
/// It is written once and never corrected. A change of the visit or 24 hours end it.
/// </summary>
public sealed class Quotation
{
    public const int HoursValid = 24;

    private Quotation() { }

    public Guid Id { get; private set; }
    public Guid VisitId { get; private set; }

    /// <summary>The visit as it was. Any later change makes this quotation old.</summary>
    public int VisitVersion { get; private set; }

    /// <summary>How many services each choice has, so that nothing can be added later. Zero: there is no second choice.</summary>
    public int Services { get; private set; }
    public int OtherServices { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ValidUntil { get; private set; }

    /// <summary>1 is the visit as entered, 2 the other choice. The clinic writes down what the patient said; it is no signature.</summary>
    public int? ChosenOption { get; private set; }
    public Guid? ChosenBy { get; private set; }
    public DateTimeOffset? ChosenAt { get; private set; }

    public static Quotation Make(Visit visit, int services, int otherServices, Guid createdBy, DateTimeOffset now) => services == 0
        ? throw new DomainRuleException("Add at least one service to the visit first.")
        : new Quotation
        {
            Id = Guid.CreateVersion7(now),
            VisitId = visit.Id,
            VisitVersion = visit.Version,
            Services = services,
            OtherServices = otherServices,
            CreatedBy = createdBy,
            CreatedAt = now,
            ValidUntil = now.AddHours(HoursValid),
        };

    public bool IsCurrent(Visit visit, DateTimeOffset now) => ChosenOption is null && now < ValidUntil && visit.IsUsable(now) && visit.Version == VisitVersion;

    /// <summary>The services of the visit are no longer the ones that were chosen.</summary>
    public bool IsOutdated(Visit visit) => visit.Version != VisitVersion + (ChosenOption is 2 ? 1 : 0);

    public void Choose(int option, Visit visit, Guid by, DateTimeOffset now)
    {
        if (option is not 1 && (option is not 2 || OtherServices == 0))
        {
            throw new DomainRuleException("This quotation has no such choice.");
        }

        if (!IsCurrent(visit, now))
        {
            throw new ClaimConflictException(ChosenOption is not null ? "The choice is already recorded." : "This quotation has ended. Make a new one.");
        }

        (ChosenOption, ChosenBy, ChosenAt) = (option, by, now);
    }
}

public sealed class QuotationLine : IPricedLine
{
    private QuotationLine() { }

    public Guid Id { get; private set; }
    public Guid QuotationId { get; private set; }
    public int Option { get; private set; }
    public int Position { get; private set; }
    public string ServiceCode { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Amount { get; private set; }
    public EyeSide Eye { get; private set; }
    public CoverageReason Finding { get; private set; }

    /// <summary>The part of the amount that the plan counts at all.</summary>
    public decimal Allowed { get; private set; }
    public decimal InsurerPays { get; private set; }
    public decimal InsurerPaysIfAgreed { get; private set; }

    public static QuotationLine Create(Guid quotationId, int option, VisitLine line, EstimatedLine estimate, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        QuotationId = quotationId,
        Option = option,
        Position = line.Position,
        ServiceCode = line.ServiceCode,
        Description = line.Description,
        Quantity = line.Quantity,
        UnitPrice = line.UnitPrice,
        Amount = line.Amount,
        Eye = line.Eye,
        Finding = estimate.Finding,
        Allowed = estimate.Allowed,
        InsurerPays = estimate.InsurerPays,
        InsurerPaysIfAgreed = estimate.InsurerPaysIfAgreed,
    };
}

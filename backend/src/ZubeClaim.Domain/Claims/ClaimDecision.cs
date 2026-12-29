using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Claims;

public enum DecisionReason
{
    MeetsPlan,
    PriceAbovePlan,
    ServiceNotCovered,
    NotEnrolled,
    MissingEvidence,
    PossibleDuplicate,
    LimitReached,
    Other,
}

/// <summary>
/// What the plan allows for one line. Zero when the rules do not give a clear yes. Most is the limit for this line alone;
/// Suggested also leaves room for the lines before it that share the same benefit.
/// </summary>
public sealed record LineAllowance(IPricedLine Line, CoverageReason Finding, decimal Most, MemberShare Share, decimal Suggested, BenefitRoom? Benefit, decimal UnitCap,
    AuthorizedService? Authorized = null)
{
    public static IReadOnlyList<LineAllowance> WorkAll(IReadOnlyList<(IPricedLine Line, CoverageFacts Facts)> lines, DateOnly serviceDate)
    {
        var result = new List<LineAllowance>();
        foreach (var (line, facts) in lines)
        {
            var finding = CoverageEvaluator.Evaluate(facts, serviceDate);
            if (finding.Outcome is not CoverageOutcome.Covered || facts.Service is not { } service)
            {
                result.Add(new LineAllowance(line, finding.Reason, 0m, default, 0m, facts.Service?.Benefit, 0m));
                continue;
            }

            var authorized = service.Authorized;
            var cap = Math.Min(Math.Min(line.UnitPrice, service.Price), authorized?.UnitCap ?? decimal.MaxValue);
            var room = service.Benefit;
            var before = room is null ? [] : result.Where(r => r.Benefit?.Id == room.Id).ToList();
            var units = before.Sum(b => b.Units(b.Suggested));
            var paid = before.Sum(b => Naira.Split(b.Suggested, b.Share).Insurer);
            var same = authorized is null ? [] : result.Where(r => r.Authorized?.LineId == authorized.LineId).ToList();
            var agreedUnits = authorized?.Units - same.Sum(b => b.Units(b.Suggested));
            var agreedAmount = authorized?.Amount - same.Sum(b => b.Suggested);
            result.Add(new LineAllowance(line, finding.Reason,
                Limit(line, cap, service.Share, Fewest(room?.UnitsLeft, authorized?.Units), room?.AmountLeft, authorized?.Amount), service.Share,
                Limit(line, cap, service.Share, Fewest(room?.UnitsLeft - units, agreedUnits), room?.AmountLeft - paid, agreedAmount), room, cap, authorized));
        }

        return result;
    }

    /// <summary>How many pieces an amount stands for. Part of a piece uses up a whole one.</summary>
    public int Units(decimal allowed) => UnitCap == 0 ? 0 : (int)decimal.Ceiling(allowed / UnitCap);

    /// <summary>The lines must also fit together, not only one by one.</summary>
    public static void RequireRoomForAll(IReadOnlyList<LineAllowance> allowances, IReadOnlyDictionary<Guid, decimal> chosen)
    {
        foreach (var shared in allowances.Where(a => a.Benefit is not null).GroupBy(a => a.Benefit!))
        {
            if (shared.Sum(a => a.Units(chosen[a.Line.Id])) > shared.Key.UnitsLeft
                || shared.Sum(a => Naira.Split(chosen[a.Line.Id], a.Share).Insurer) > shared.Key.AmountLeft)
            {
                throw new DomainRuleException($"Together this is more than what is left of the benefit \"{shared.Key.Name}\".");
            }
        }

        foreach (var agreed in allowances.Where(a => a.Authorized is not null).GroupBy(a => a.Authorized!))
        {
            if (agreed.Sum(a => a.Units(chosen[a.Line.Id])) > agreed.Key.Units || agreed.Sum(a => chosen[a.Line.Id]) > agreed.Key.Amount)
            {
                throw new DomainRuleException($"{agreed.First().Line.ServiceCode}: together this is more than what was authorized.");
            }
        }
    }

    private static int? Fewest(int? one, int? other) => one is null ? other : other is null ? one : Math.Min(one.Value, other.Value);

    private static decimal Limit(IPricedLine line, decimal cap, MemberShare share, int? unitsLeft, decimal? amountLeft, decimal? agreed)
    {
        var most = Math.Min(cap * Math.Min(line.Quantity, Math.Max(unitsLeft ?? line.Quantity, 0)), Math.Max(agreed ?? decimal.MaxValue, 0));
        return amountLeft is { } left ? Naira.MostWithin(most, left, share) : most;
    }
}

/// <summary>A reviewer's decision. It is never edited or removed; an appeal adds another one.</summary>
public sealed class ClaimDecision
{
    private ClaimDecision() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid RevisionId { get; private set; }
    public int Round { get; private set; }
    public ClaimState Outcome { get; private set; }
    public DecisionReason Reason { get; private set; }
    public string? Note { get; private set; }
    public decimal Submitted { get; private set; }
    public decimal Allowed { get; private set; }
    public decimal MemberPays { get; private set; }
    public decimal InsurerPays { get; private set; }
    public string RuleVersion { get; private set; } = null!;

    /// <summary>Fixed when the decision is made, so changing the setting later does not change old decisions.</summary>
    public bool NeedsSecondApproval { get; private set; }
    public Guid DecidedBy { get; private set; }
    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>The reviewer sets an amount per line; the outcome and every total follow from those amounts.</summary>
    public static (ClaimDecision Decision, IReadOnlyList<ClaimDecisionLine> Lines) Make(Guid claimId, Guid revisionId, int round,
        IReadOnlyList<LineAllowance> allowances, IReadOnlyDictionary<Guid, decimal> chosen, DecisionReason reason, string? note,
        Guid decidedBy, DateTimeOffset now, decimal secondApprovalAbove = decimal.MaxValue)
    {
        if (chosen.Count != allowances.Count || allowances.Any(a => !chosen.ContainsKey(a.Line.Id)))
        {
            throw new DomainRuleException("Give an amount for every service on the claim.");
        }

        var id = Guid.CreateVersion7(now);
        var lines = allowances.Select(a => ClaimDecisionLine.Create(id, a, chosen[a.Line.Id], now)).ToList();
        LineAllowance.RequireRoomForAll(allowances, chosen);
        var submitted = allowances.Sum(a => a.Line.Amount);
        var allowed = lines.Sum(l => l.Allowed);
        var outcome = allowed == 0 ? ClaimState.Denied : allowed == submitted ? ClaimState.Approved : ClaimState.PartiallyApproved;
        if (outcome is not ClaimState.Approved && (reason is DecisionReason.MeetsPlan || string.IsNullOrWhiteSpace(note)))
        {
            throw new DomainRuleException("Explain why the full amount is not approved, and choose a matching reason.");
        }

        return (new ClaimDecision
        {
            Id = id,
            ClaimId = claimId,
            RevisionId = revisionId,
            Round = round,
            Outcome = outcome,
            Reason = reason,
            Note = string.IsNullOrWhiteSpace(note) ? null : PlainNote.Require(note),
            Submitted = submitted,
            Allowed = allowed,
            MemberPays = lines.Sum(l => l.MemberPays),
            InsurerPays = lines.Sum(l => l.InsurerPays),
            RuleVersion = CoverageEvaluator.RuleVersion,
            NeedsSecondApproval = lines.Sum(l => l.InsurerPays) > secondApprovalAbove,
            DecidedBy = decidedBy,
            DecidedAt = now,
        }, lines);
    }
}

public sealed class ClaimDecisionLine
{
    private ClaimDecisionLine() { }

    public Guid Id { get; private set; }
    public Guid DecisionId { get; private set; }
    public Guid LineId { get; private set; }
    public CoverageReason Finding { get; private set; }
    public decimal Allowed { get; private set; }
    public decimal MemberPays { get; private set; }
    public decimal InsurerPays { get; private set; }

    public static ClaimDecisionLine Create(Guid decisionId, LineAllowance allowance, decimal allowed, DateTimeOffset now)
    {
        if (Naira.Require(allowed, "allowed amount") > allowance.Most)
        {
            throw new DomainRuleException($"{allowance.Line.ServiceCode}: the plan allows at most {allowance.Most:0.00}.");
        }

        var (member, insurer) = Naira.Split(allowed, allowance.Share);
        return new ClaimDecisionLine
        {
            Id = Guid.CreateVersion7(now),
            DecisionId = decisionId,
            LineId = allowance.Line.Id,
            Finding = allowance.Finding,
            Allowed = allowed,
            MemberPays = member,
            InsurerPays = insurer,
        };
    }
}

/// <summary>
/// One use of a benefit. The database writes it when a decision is saved and ends it when the decision no longer counts;
/// our program only reads it (ADR-033).
/// </summary>
public sealed class BenefitUse
{
    private BenefitUse() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid BenefitId { get; private set; }
    public string BenefitCode { get; private set; } = null!;
    public DateOnly ServiceDate { get; private set; }
    public int Units { get; private set; }
    public decimal Amount { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid DecisionId { get; private set; }
    public Guid DecisionLineId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }
}

/// <summary>Money set aside from the member's yearly limit. An appeal releases it and sets aside the new amount.</summary>
public sealed class BenefitReservation
{
    private BenefitReservation() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid PlanVersionId { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid DecisionId { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }

    public static BenefitReservation Create(Claim claim, Guid planVersionId, ClaimDecision decision, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        InsurerId = claim.InsurerId,
        MemberId = claim.MemberId,
        PlanVersionId = planVersionId,
        ClaimId = claim.Id,
        DecisionId = decision.Id,
        Amount = decision.InsurerPays,
        CreatedAt = now,
    };

    public void Release(DateTimeOffset now) => ReleasedAt ??= now;
}

/// <summary>The second reviewer's answer to a large decision. It is added next to the decision, which never changes.</summary>
public sealed class DecisionConfirmation
{
    private DecisionConfirmation() { }

    public Guid DecisionId { get; private set; }
    public bool Agreed { get; private set; }
    public string? Note { get; private set; }
    public Guid By { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static DecisionConfirmation Create(ClaimDecision decision, bool agreed, string? note, Guid by, DateTimeOffset now)
    {
        if (decision.DecidedBy == by)
        {
            throw new DomainRuleException("Another reviewer must confirm this decision.");
        }

        return new DecisionConfirmation
        {
            DecisionId = decision.Id,
            Agreed = agreed,
            Note = agreed && string.IsNullOrWhiteSpace(note) ? null : PlainNote.Require(note ?? string.Empty),
            By = by,
            At = now,
        };
    }
}

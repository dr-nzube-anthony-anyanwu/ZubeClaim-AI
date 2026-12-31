using System.Security.Cryptography;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Authorizations;

public enum AuthorizationState
{
    Requested,
    UnderReview,
    NeedsInformation,

    /// <summary>Decided, but large enough to need a second reviewer. The clinic does not see the decision yet.</summary>
    AwaitingSecondApproval,
    Approved,
    PartiallyApproved,
    Refused,
    Cancelled,

    /// <summary>The insurer took an unused approval back before the day of care, and said why.</summary>
    Withdrawn,
}

/// <summary>Every allowed step, and who may take it. Anything not listed here is refused.</summary>
public static class AuthorizationSteps
{
    private static readonly Dictionary<(AuthorizationState From, AuthorizationState To), ClaimParty> Allowed = new()
    {
        [(AuthorizationState.Requested, AuthorizationState.UnderReview)] = ClaimParty.Reviewer,
        [(AuthorizationState.UnderReview, AuthorizationState.NeedsInformation)] = ClaimParty.Reviewer,
        [(AuthorizationState.NeedsInformation, AuthorizationState.Requested)] = ClaimParty.Provider,
        [(AuthorizationState.UnderReview, AuthorizationState.Approved)] = ClaimParty.Reviewer,
        [(AuthorizationState.UnderReview, AuthorizationState.PartiallyApproved)] = ClaimParty.Reviewer,
        [(AuthorizationState.UnderReview, AuthorizationState.Refused)] = ClaimParty.Reviewer,
        [(AuthorizationState.UnderReview, AuthorizationState.AwaitingSecondApproval)] = ClaimParty.Reviewer,
        [(AuthorizationState.AwaitingSecondApproval, AuthorizationState.Approved)] = ClaimParty.Reviewer,
        [(AuthorizationState.AwaitingSecondApproval, AuthorizationState.PartiallyApproved)] = ClaimParty.Reviewer,
        [(AuthorizationState.AwaitingSecondApproval, AuthorizationState.UnderReview)] = ClaimParty.Reviewer,
        [(AuthorizationState.Requested, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        [(AuthorizationState.UnderReview, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        [(AuthorizationState.NeedsInformation, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        // The clinic sees "under review" here, so cancelling must work just like there. Otherwise the refusal would tell it more.
        [(AuthorizationState.AwaitingSecondApproval, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        [(AuthorizationState.Approved, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        [(AuthorizationState.PartiallyApproved, AuthorizationState.Cancelled)] = ClaimParty.Provider,
        [(AuthorizationState.Approved, AuthorizationState.Withdrawn)] = ClaimParty.Reviewer,
        [(AuthorizationState.PartiallyApproved, AuthorizationState.Withdrawn)] = ClaimParty.Reviewer,
    };

    public static bool IsAllowed(AuthorizationState from, AuthorizationState to, ClaimParty by) =>
        Allowed.TryGetValue((from, to), out var party) && party == by;
}

/// <summary>From when until when treatment is authorized, and how long the benefit stays set aside for the claim.</summary>
public sealed record AuthorizationTerm(DateOnly ValidFrom, DateOnly ValidUntil, DateOnly HeldUntil)
{
    /// <summary>After the last day of treatment the clinic still needs time to send its claim.</summary>
    public const int DaysToClaim = 14;

    /// <summary>
    /// Valid from the day of the request, because care must never wait for an answer. A late request counts only for its own day.
    /// </summary>
    public static AuthorizationTerm Work(DateOnly requestedOn, DateOnly treatmentDate, bool isLate, DateOnly decidedOn, int days, DateOnly enrolledUntil)
    {
        var until = isLate ? treatmentDate : Later(decidedOn.AddDays(days), treatmentDate);
        until = until > enrolledUntil ? enrolledUntil : until;
        var from = treatmentDate < requestedOn ? treatmentDate : requestedOn;
        return until < from
            ? throw new DomainRuleException("The person's plan ends before this treatment.")
            : new AuthorizationTerm(from, until, Later(until, decidedOn).AddDays(DaysToClaim));
    }

    private static DateOnly Later(DateOnly one, DateOnly other) => one > other ? one : other;
}

/// <summary>
/// A clinic's question before treatment: may we do this, and will the plan cover it? A person at the insurer answers.
/// An approval sets the benefit aside. It is not a payment; the claim is still decided separately (ADR-035).
/// </summary>
public sealed class TreatmentAuthorization
{
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // nothing that looks like something else

    private TreatmentAuthorization() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid EnrollmentId { get; private set; }
    public Guid EligibilityCheckId { get; private set; }

    /// <summary>Chosen by the browser, so sending the same request twice creates one request.</summary>
    public Guid CreationKey { get; private set; }
    public DateOnly TreatmentDate { get; private set; }

    /// <summary>The visit it was asked from, if there was one.</summary>
    public Guid? VisitId { get; private set; }
    public string Reason { get; private set; } = null!;

    /// <summary>Why the clinic could not ask before treatment. Only for a late request.</summary>
    public string? LateReason { get; private set; }
    public AuthorizationState State { get; private set; }
    public Guid? AssignedTo { get; private set; }
    public int Version { get; private set; }

    /// <summary>For people to quote. It opens nothing by itself.</summary>
    public string? Code { get; private set; }
    public DateOnly? ValidFrom { get; private set; }
    public DateOnly? ValidUntil { get; private set; }
    public DateOnly? HeldUntil { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The insurer's own promise on the day of the request. A later change of its settings does not touch it. Empty for older requests.</summary>
    public int? AnswerHours { get; private set; }

    /// <summary>Not answered yet, as far as the clinic knows.</summary>
    public bool IsWaiting => State is AuthorizationState.Requested or AuthorizationState.UnderReview or AuthorizationState.NeedsInformation or AuthorizationState.AwaitingSecondApproval;

    public bool IsApproved => State is AuthorizationState.Approved or AuthorizationState.PartiallyApproved;

    public static TreatmentAuthorization Request(Guid providerId, Guid insurerId, Guid memberId, Guid enrollmentId, Guid checkId, Guid creationKey,
        DateOnly treatmentDate, string reason, string? lateReason, int validDays, Guid createdBy, DateTimeOffset now, Guid? visitId = null,
        int answerHours = AnswerTime.DefaultHours, int lateDays = AnswerTime.DefaultLateDays)
    {
        var today = BusinessCalendar.Today(now);
        var isLate = treatmentDate < today;
        if (treatmentDate < today.AddDays(-lateDays))
        {
            throw new DomainRuleException($"A late request is possible up to {lateDays} days after treatment.");
        }

        if (treatmentDate > today.AddDays(validDays))
        {
            throw new DomainRuleException($"This insurer authorizes at most {validDays} days ahead. Ask again closer to the treatment.");
        }

        if (isLate == string.IsNullOrWhiteSpace(lateReason))
        {
            throw new DomainRuleException(isLate ? "Explain why you could not ask before the treatment." : "This is not a late request, so leave that explanation out.");
        }

        return new TreatmentAuthorization
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            MemberId = memberId,
            EnrollmentId = enrollmentId,
            EligibilityCheckId = checkId,
            CreationKey = creationKey,
            TreatmentDate = treatmentDate,
            VisitId = visitId,
            Reason = PlainNote.Require(reason),
            LateReason = isLate ? PlainNote.Require(lateReason!) : null,
            State = AuthorizationState.Requested,
            Version = 1,
            CreatedBy = createdBy,
            CreatedAt = now,
            AnswerHours = AnswerTime.RequireHours(answerHours),
        };
    }

    /// <summary>A file came or went. Whoever is deciding must look again. While a second reviewer is asked it works too; a refusal would tell the clinic.</summary>
    public void FilesChanged()
    {
        if (!IsWaiting)
        {
            throw new ClaimConflictException("Files can only be added before the insurer has answered.");
        }

        Version++;
    }

    public void RequireVersion(int seen)
    {
        if (seen != Version)
        {
            throw new ClaimConflictException("Someone changed this request. Reload it and try again.");
        }
    }

    /// <summary>Moves the request and returns the previous state for the history.</summary>
    public AuthorizationState MoveTo(AuthorizationState next, ClaimParty by)
    {
        if (!AuthorizationSteps.IsAllowed(State, next, by))
        {
            throw new ClaimConflictException("This step is not possible for the request right now.");
        }

        var previous = State;
        State = next;
        if (next is AuthorizationState.Requested || (previous, next) is (AuthorizationState.AwaitingSecondApproval, AuthorizationState.UnderReview))
        {
            AssignedTo = null;
        }

        Version++;
        return previous;
    }

    public AuthorizationState Approve(AuthorizationState outcome, AuthorizationTerm term)
    {
        if (outcome is not (AuthorizationState.Approved or AuthorizationState.PartiallyApproved))
        {
            throw new InvalidOperationException("Only an approval has a code.");
        }

        var previous = MoveTo(outcome, ClaimParty.Reviewer);
        (Code, ValidFrom, ValidUntil, HeldUntil) = ("DEMO-AUTH-" + RandomNumberGenerator.GetString(CodeLetters, 10), term.ValidFrom, term.ValidUntil, term.HeldUntil);
        return previous;
    }

    public AuthorizationState Take(Guid reviewer)
    {
        if (State is AuthorizationState.UnderReview && AssignedTo is null)
        {
            AssignedTo = reviewer;
            Version++;
            return State;
        }

        if (State is AuthorizationState.UnderReview && AssignedTo != reviewer)
        {
            throw new ClaimConflictException("Another reviewer is already working on this request.");
        }

        var previous = MoveTo(AuthorizationState.UnderReview, ClaimParty.Reviewer);
        AssignedTo = reviewer;
        return previous;
    }

    public void Release()
    {
        if (State is not AuthorizationState.UnderReview || AssignedTo is null)
        {
            throw new ClaimConflictException("Nobody is reviewing this request right now.");
        }

        AssignedTo = null;
        Version++;
    }

    public void RequireReviewer(Guid reviewer)
    {
        if (State is not AuthorizationState.UnderReview || AssignedTo != reviewer)
        {
            throw new ClaimConflictException("Take this request before working on it.");
        }
    }

    public bool Fits(Claim claim) => IsApproved && ProviderId == claim.ProviderId && InsurerId == claim.InsurerId && MemberId == claim.MemberId
        && EnrollmentId == claim.EnrollmentId && claim.ServiceDate >= ValidFrom && claim.ServiceDate <= ValidUntil;
}

public sealed class AuthorizationLine : IPricedLine
{
    public const int Most = 10;

    private AuthorizationLine() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public int Position { get; private set; }
    public string ServiceCode { get; private set; } = null!;

    /// <summary>The plan's own words, never the clinic's.</summary>
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Amount { get; private set; }
    public EyeSide Eye { get; private set; }

    public static AuthorizationLine Create(Guid authorizationId, int position, string serviceCode, string description, int quantity, decimal unitPrice, DateTimeOffset now,
        EyeSide eye = EyeSide.NotStated)
    {
        if (quantity is < 1 or > 100)
        {
            throw new DomainRuleException("The number of pieces must be between 1 and 100.");
        }

        var price = Naira.Require(unitPrice, "price");
        return new AuthorizationLine
        {
            Id = Guid.CreateVersion7(now),
            AuthorizationId = authorizationId,
            Position = position,
            ServiceCode = Coverage.ServiceCode.Require(serviceCode),
            Description = description,
            Quantity = quantity,
            UnitPrice = price,
            Amount = Naira.Require(price * quantity, "amount"),
            Eye = eye,
        };
    }
}

/// <summary>A reviewer's answer. It is never edited; if a second reviewer sends it back, another one follows.</summary>
public sealed class AuthorizationDecision
{
    private AuthorizationDecision() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public int Round { get; private set; }
    public AuthorizationState Outcome { get; private set; }
    public string? Note { get; private set; }
    public decimal Allowed { get; private set; }
    public decimal InsurerPays { get; private set; }
    public string RuleVersion { get; private set; } = null!;
    public bool NeedsSecondApproval { get; private set; }
    public Guid DecidedBy { get; private set; }
    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>The same limits as for a claim. The reviewer sets an amount per service; everything else follows.</summary>
    public static (AuthorizationDecision Decision, IReadOnlyList<AuthorizationDecisionLine> Lines) Make(Guid authorizationId, int round,
        IReadOnlyList<LineAllowance> allowances, IReadOnlyDictionary<Guid, decimal> chosen, string? note, Guid decidedBy, DateTimeOffset now,
        decimal secondApprovalAbove)
    {
        if (chosen.Count != allowances.Count || allowances.Any(a => !chosen.ContainsKey(a.Line.Id)))
        {
            throw new DomainRuleException("Give an amount for every service of the request.");
        }

        var id = Guid.CreateVersion7(now);
        var lines = allowances.Select(a => AuthorizationDecisionLine.Create(id, a, chosen[a.Line.Id], now)).ToList();
        LineAllowance.RequireRoomForAll(allowances, chosen, isClaim: false);
        var allowed = lines.Sum(l => l.Allowed);
        var outcome = allowed == 0 ? AuthorizationState.Refused
            : allowed == allowances.Sum(a => a.Line.Amount) ? AuthorizationState.Approved : AuthorizationState.PartiallyApproved;
        if (outcome is not AuthorizationState.Approved && string.IsNullOrWhiteSpace(note))
        {
            throw new DomainRuleException("Explain why not everything is approved.");
        }

        var insurer = lines.Sum(l => l.InsurerPays);
        return (new AuthorizationDecision
        {
            Id = id,
            AuthorizationId = authorizationId,
            Round = round,
            Outcome = outcome,
            Note = string.IsNullOrWhiteSpace(note) ? null : PlainNote.Require(note),
            Allowed = allowed,
            InsurerPays = insurer,
            RuleVersion = CoverageEvaluator.RuleVersion,
            NeedsSecondApproval = insurer > secondApprovalAbove,
            DecidedBy = decidedBy,
            DecidedAt = now,
        }, lines);
    }
}

public sealed class AuthorizationDecisionLine
{
    private AuthorizationDecisionLine() { }

    public Guid Id { get; private set; }
    public Guid DecisionId { get; private set; }
    public Guid LineId { get; private set; }
    public int Units { get; private set; }

    /// <summary>The highest price per piece that a claim can use.</summary>
    public decimal UnitCap { get; private set; }
    public decimal Allowed { get; private set; }
    public decimal MemberPays { get; private set; }
    public decimal InsurerPays { get; private set; }

    internal static AuthorizationDecisionLine Create(Guid decisionId, LineAllowance allowance, decimal allowed, DateTimeOffset now)
    {
        if (Naira.Require(allowed, "allowed amount") > allowance.Most)
        {
            throw new DomainRuleException($"{allowance.Line.ServiceCode}: the plan allows at most {allowance.Most:0.00}.");
        }

        var (member, insurer) = Naira.Split(allowed, allowance.Share);
        return new AuthorizationDecisionLine
        {
            Id = Guid.CreateVersion7(now),
            DecisionId = decisionId,
            LineId = allowance.Line.Id,
            Units = allowance.Pieces(allowed),
            UnitCap = allowance.UnitCap,
            Allowed = allowed,
            MemberPays = member,
            InsurerPays = insurer,
        };
    }
}

public sealed class AuthorizationConfirmation
{
    private AuthorizationConfirmation() { }

    public Guid DecisionId { get; private set; }
    public bool Agreed { get; private set; }
    public string? Note { get; private set; }
    public Guid By { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static AuthorizationConfirmation Create(AuthorizationDecision decision, bool agreed, string? note, Guid by, DateTimeOffset now) =>
        decision.DecidedBy == by
            ? throw new DomainRuleException("Another reviewer must confirm this decision.")
            : new AuthorizationConfirmation
            {
                DecisionId = decision.Id,
                Agreed = agreed,
                Note = agreed && string.IsNullOrWhiteSpace(note) ? null : PlainNote.Require(note ?? string.Empty),
                By = by,
                At = now,
            };
}

/// <summary>
/// A benefit set aside for an approved service. Only the database writes it: it is added with the decision, kept while a claim
/// uses it, and no longer counts once that claim is decided, the time is over or the clinic cancels.
/// </summary>
public sealed class AuthorizationHold
{
    private AuthorizationHold() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public Guid DecisionLineId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid PlanVersionId { get; private set; }
    public Guid? BenefitId { get; private set; }
    public string? BenefitCode { get; private set; }
    public DateOnly ServiceDate { get; private set; }
    public int Units { get; private set; }
    public decimal Amount { get; private set; }
    public int Frames { get; private set; }
    public int Lenses { get; private set; }
    public Guid? LargerId { get; private set; }

    /// <summary>Empty while a second reviewer still has to agree.</summary>
    public DateOnly? HeldUntil { get; private set; }
    public Guid? KeptBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }
}

/// <summary>History that both sides can read. It is only ever added to.</summary>
public sealed class AuthorizationEvent
{
    private AuthorizationEvent() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public int AuthorizationVersion { get; private set; }
    public AuthorizationState? From { get; private set; }
    public AuthorizationState To { get; private set; }
    public string? Note { get; private set; }
    public Guid ActorId { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static AuthorizationEvent Record(TreatmentAuthorization authorization, AuthorizationState? from, Guid actorId, string? note, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        AuthorizationId = authorization.Id,
        AuthorizationVersion = authorization.Version,
        From = from,
        To = authorization.State,
        Note = note,
        ActorId = actorId,
        At = now,
    };
}

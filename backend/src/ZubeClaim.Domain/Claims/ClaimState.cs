namespace ZubeClaim.Domain.Claims;

public enum ClaimState
{
    Draft,
    Submitted,
    UnderReview,
    NeedsInformation,
    Resubmitted,
    Approved,
    PartiallyApproved,
    Denied,
    AppealPending,
    Cancelled,

    /// <summary>Decided, but the amount is large enough to need a second reviewer. The clinic does not see the decision yet.</summary>
    AwaitingSecondApproval,
    SettlementPending,
    SettlementFailed,
    Settled,
    Reversed,
}

public enum ClaimParty
{
    Provider,
    Reviewer,

    /// <summary>The insurer's settlement officers.</summary>
    Payer,
}

/// <summary>Every allowed step, and who may take it. Anything not listed here is refused (docs/04).</summary>
public static class ClaimSteps
{
    private static readonly Dictionary<(ClaimState From, ClaimState To), ClaimParty> Allowed = new()
    {
        [(ClaimState.Draft, ClaimState.Submitted)] = ClaimParty.Provider,
        [(ClaimState.Draft, ClaimState.Cancelled)] = ClaimParty.Provider,
        [(ClaimState.Submitted, ClaimState.UnderReview)] = ClaimParty.Reviewer,
        [(ClaimState.UnderReview, ClaimState.NeedsInformation)] = ClaimParty.Reviewer,
        [(ClaimState.NeedsInformation, ClaimState.Resubmitted)] = ClaimParty.Provider,
        [(ClaimState.Resubmitted, ClaimState.UnderReview)] = ClaimParty.Reviewer,
        [(ClaimState.UnderReview, ClaimState.Approved)] = ClaimParty.Reviewer,
        [(ClaimState.UnderReview, ClaimState.PartiallyApproved)] = ClaimParty.Reviewer,
        [(ClaimState.UnderReview, ClaimState.Denied)] = ClaimParty.Reviewer,
        [(ClaimState.PartiallyApproved, ClaimState.AppealPending)] = ClaimParty.Provider,
        [(ClaimState.Denied, ClaimState.AppealPending)] = ClaimParty.Provider,
        [(ClaimState.AppealPending, ClaimState.UnderReview)] = ClaimParty.Reviewer,
        [(ClaimState.UnderReview, ClaimState.AwaitingSecondApproval)] = ClaimParty.Reviewer,
        [(ClaimState.AwaitingSecondApproval, ClaimState.Approved)] = ClaimParty.Reviewer,
        [(ClaimState.AwaitingSecondApproval, ClaimState.PartiallyApproved)] = ClaimParty.Reviewer,
        [(ClaimState.AwaitingSecondApproval, ClaimState.UnderReview)] = ClaimParty.Reviewer,
        [(ClaimState.Approved, ClaimState.SettlementPending)] = ClaimParty.Payer,
        [(ClaimState.PartiallyApproved, ClaimState.SettlementPending)] = ClaimParty.Payer,
        [(ClaimState.SettlementPending, ClaimState.Settled)] = ClaimParty.Payer,
        [(ClaimState.SettlementPending, ClaimState.SettlementFailed)] = ClaimParty.Payer,
        [(ClaimState.SettlementFailed, ClaimState.SettlementPending)] = ClaimParty.Payer,
        [(ClaimState.SettlementPending, ClaimState.Approved)] = ClaimParty.Payer,
        [(ClaimState.SettlementPending, ClaimState.PartiallyApproved)] = ClaimParty.Payer,
        [(ClaimState.SettlementFailed, ClaimState.Approved)] = ClaimParty.Payer,
        [(ClaimState.SettlementFailed, ClaimState.PartiallyApproved)] = ClaimParty.Payer,
        [(ClaimState.Settled, ClaimState.Reversed)] = ClaimParty.Payer,
    };

    public static bool IsAllowed(ClaimState from, ClaimState to, ClaimParty by) =>
        Allowed.TryGetValue((from, to), out var party) && party == by;

    /// <summary>The insured person may appeal until a payment is prepared, even after the clinic accepted (ADR-024).</summary>
    public static bool MemberMayAppeal(ClaimState state) => state is ClaimState.Denied or ClaimState.PartiallyApproved;
}

/// <summary>The claim is not in a state that allows this, or someone changed it first.</summary>
public sealed class ClaimConflictException(string message) : Exception(message);

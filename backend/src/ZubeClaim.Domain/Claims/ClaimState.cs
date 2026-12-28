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
}

public enum ClaimParty
{
    Provider,
    Reviewer,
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
    };

    public static bool IsAllowed(ClaimState from, ClaimState to, ClaimParty by) =>
        Allowed.TryGetValue((from, to), out var party) && party == by;
}

/// <summary>The claim is not in a state that allows this, or someone changed it first.</summary>
public sealed class ClaimConflictException(string message) : Exception(message);

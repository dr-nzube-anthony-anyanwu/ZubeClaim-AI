namespace ZubeClaim.Domain.Claims;

/// <summary>What a person should look at before sending a claim. Fixed rules, no model, and never a word about the decision.</summary>
public enum ReadinessKind
{
    // These already stop a claim from being sent.
    NoServices,
    FileNotScanned,
    EyeMissing,

    // Everything below is advice.
    ApprovalMissing,
    ApprovalChoice,
    ApprovalEndsSoon,
    NotPaid,
    PriceAbovePlan,
    MoreThanLeft,
    DiffersFromVisit,

    /// <summary>The coverage check is older than 24 hours, so prices and limits were not looked at.</summary>
    CheckTooOld,
}

public static class ReadinessRules
{
    /// <summary>The same time in which the list of work warns.</summary>
    public const int SoonDays = 3;

    public static bool Stops(this ReadinessKind kind) => kind is ReadinessKind.NoServices or ReadinessKind.FileNotScanned or ReadinessKind.EyeMissing;
}

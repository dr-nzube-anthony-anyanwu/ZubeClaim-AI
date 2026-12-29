using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ZubeClaim.Infrastructure.Persistence;

public static class DatabaseErrors
{
    /// <summary>Raised by our own triggers when something published would be changed.</summary>
    public const string PublishedIsFinal = "ZC001";

    /// <summary>Raised when an approval would exceed the member's yearly limit.</summary>
    public const string OverLimit = "ZC002";

    /// <summary>Raised when a claim step is not allowed or submitted content would be changed.</summary>
    public const string ClaimIsLocked = "ZC003";

    /// <summary>Raised when a strong hint still waits for a reviewer's answer.</summary>
    public const string HintNotAnswered = "ZC005";

    /// <summary>Raised when a decision would use more of a benefit than what is left.</summary>
    public const string BenefitUsedUp = "ZC006";

    public static bool IsBenefitUsedUp(Exception exception) =>
        ((exception as DbUpdateException)?.InnerException ?? exception) is PostgresException { SqlState: BenefitUsedUp };

    public static bool IsOverLimit(Exception exception) =>
        (exception as DbUpdateException)?.InnerException is PostgresException { SqlState: OverLimit };

    /// <summary>True when the database refused a change because it clashes with an existing record.</summary>
    public static bool IsConflict(Exception exception) =>
        ((exception as DbUpdateException)?.InnerException ?? exception) is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation or PublishedIsFinal or ClaimIsLocked or HintNotAnswered
        };

    /// <summary>True when the database was unreachable or too busy, so the same request may work a moment later.</summary>
    public static bool IsBusy(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is NpgsqlException { IsTransient: true })
            {
                return true;
            }
        }

        return false;
    }
}

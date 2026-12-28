using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ZubeClaim.Infrastructure.Persistence;

public static class DatabaseErrors
{
    /// <summary>Raised by our own triggers when something published would be changed.</summary>
    public const string PublishedIsFinal = "ZC001";

    /// <summary>True when the database refused a change because it clashes with an existing record.</summary>
    public static bool IsConflict(Exception exception) =>
        (exception as DbUpdateException)?.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation or PublishedIsFinal
        };
}

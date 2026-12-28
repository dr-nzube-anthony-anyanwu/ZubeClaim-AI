namespace ZubeClaim.Api.Security;

public static class RequestLimits
{
    /// <summary>1 MiB. Document uploads in Phase 04 will set their own limit on their own endpoint.</summary>
    public const long MaxBodyBytes = 1024 * 1024;
}

using Microsoft.AspNetCore.Identity;

namespace ZubeClaim.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Fingerprint of the last accepted app code, so the same code cannot be used twice.</summary>
    public byte[]? LastCodeHash { get; set; }

    public DateTimeOffset? LastCodeAt { get; set; }
}

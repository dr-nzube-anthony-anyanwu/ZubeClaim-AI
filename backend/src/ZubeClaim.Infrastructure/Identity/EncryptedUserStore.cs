using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Identity;

/// <summary>
/// Encrypts authenticator secrets and recovery codes before they reach the database.
/// By default Identity stores them as plain text.
/// </summary>
public sealed class EncryptedUserStore(
    ZubeClaimDbContext context, IDataProtectionProvider protection, IdentityErrorDescriber? describer = null)
    : UserOnlyStore<ApplicationUser, ZubeClaimDbContext, Guid>(context, describer)
{
    private readonly IDataProtector _protector = protection.CreateProtector("ZubeClaim.UserTokens.v1");

    public override Task SetTokenAsync(ApplicationUser user, string loginProvider, string name, string? value,
        CancellationToken cancellationToken) =>
        base.SetTokenAsync(user, loginProvider, name, value is null ? null : _protector.Protect(value), cancellationToken);

    public override async Task<string?> GetTokenAsync(ApplicationUser user, string loginProvider, string name,
        CancellationToken cancellationToken) =>
        await base.GetTokenAsync(user, loginProvider, name, cancellationToken) is { } value
            ? _protector.Unprotect(value)
            : null;
}

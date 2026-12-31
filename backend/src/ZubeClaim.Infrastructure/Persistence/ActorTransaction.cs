using Microsoft.EntityFrameworkCore;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>
/// Tells the database who is asking, for one transaction only. "true" in set_config means the values vanish at
/// commit or rollback, so a reused connection never remembers the previous person.
/// The database then checks the membership itself (see the RowSecurity migration).
/// </summary>
public sealed class ActorTransaction(ZubeClaimDbContext database)
{
    public async Task<T> RunAsync<T>(Guid? userId, Guid? organizationId,
        Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken, byte[]? invitationHash = null, Guid? childId = null)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await SetAsync(database, userId, organizationId, invitationHash, childId, cancellationToken);
        var result = await work(database);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task EnterOrganizationAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken) =>
        database.Database.CurrentTransaction is null
            ? throw new InvalidOperationException("A transaction is required.")
            : SetAsync(database, userId, organizationId, null, null, cancellationToken);

    private static async Task SetAsync(ZubeClaimDbContext database, Guid? userId, Guid? organizationId, byte[]? invitationHash,
        Guid? childId, CancellationToken cancellationToken)
    {
        var user = userId?.ToString() ?? string.Empty;
        var organization = organizationId?.ToString() ?? string.Empty;
        var child = childId?.ToString() ?? string.Empty; // only a wish: the database looks for a valid link itself
        var hash = invitationHash is null ? string.Empty : Convert.ToHexStringLower(invitationHash);
        await database.Database.ExecuteSqlAsync(
            $"SELECT set_config('app.user_id', {user}, true), set_config('app.org_id', {organization}, true), set_config('app.invitation_hash', {hash}, true), set_config('app.child_id', {child}, true)",
            cancellationToken);
    }
}

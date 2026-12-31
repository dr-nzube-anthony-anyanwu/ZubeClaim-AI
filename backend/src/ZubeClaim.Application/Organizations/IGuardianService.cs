using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Organizations;

/// <summary>LastDay is the day before the child's 18th birthday. IsActive says whether the parent or guardian sees anything today.</summary>
public sealed record GuardianLinkView(Guid Id, string ChildNumber, string ChildName, string GuardianNumber, string GuardianName, GuardianRelation Relation,
    GuardianProof Proof, DateTimeOffset CreatedAt, DateOnly LastDay, DateTimeOffset? EndedAt, bool IsActive);

/// <summary>For the insurer's administrator: who may see a child's cover and claims.</summary>
public interface IGuardianService
{
    Task<IReadOnlyList<GuardianLinkView>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid?> LinkAsync(Actor actor, Guid childId, Guid guardianId, GuardianRelation relation, GuardianProof proof, CancellationToken cancellationToken);
    Task<bool> EndAsync(Actor actor, Guid linkId, CancellationToken cancellationToken);
}

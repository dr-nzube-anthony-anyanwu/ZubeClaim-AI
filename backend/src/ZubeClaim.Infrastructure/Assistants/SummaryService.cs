using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Assistants;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Assistants;

public sealed class SummaryService(ActorTransaction transactions, AuditTrail audit, IModelGateway gateway, TimeProvider clock) : ISummaryService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task<SummaryStatus?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, StaffRole.Auditor, async database =>
        {
            var claim = await database.Claims.AsNoTracking().Where(c => c.Id == claimId).Select(c => new { c.CurrentRevision }).SingleOrDefaultAsync(cancellationToken);
            if (claim is null)
            {
                return null;
            }

            var state = await database.SummaryJobs.AsNoTracking().Where(j => j.ClaimId == claimId).OrderByDescending(j => j.CreatedAt).Select(j => j.State).FirstOrDefaultAsync(cancellationToken);
            var found = await database.ClaimSummaries.AsNoTracking().Where(s => s.ClaimId == claimId).OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(cancellationToken);
            return new SummaryStatus(state is null ? null : Enum.Parse<SummaryState>(state), found is null ? null : new SummaryView(
                JsonSerializer.Deserialize<IReadOnlyList<SummarySentence>>(found.Sentences, Json)!, JsonSerializer.Deserialize<IReadOnlyList<Fact>>(found.Facts, Json)!,
                found.Model, found.Provider, found.WhyBuiltIn, found.CostUsd, found.Milliseconds, found.CreatedAt, found.Revision == claim.CurrentRevision), gateway.IsLive);
        }, cancellationToken);

    public Task<bool> RequestAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, null, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null)
            {
                return false;
            }

            if (!await database.ClaimRevisions.AnyAsync(r => r.ClaimId == claimId && r.Number == claim.CurrentRevision && r.SubmittedAt != null, cancellationToken))
            {
                throw new DomainRuleException("The clinic is still working on this claim.");
            }

            if (await database.SummaryJobs.AnyAsync(j => j.ClaimId == claimId && (j.State == "Waiting" || j.State == "Running"), cancellationToken))
            {
                return true; // pressing twice asks once
            }

            database.SummaryJobs.Add(SummaryJob.Create(claimId, claim.InsurerId, claim.CurrentRevision, actor.UserId, clock.GetUtcNow()));
            audit.Add("claim.summary_requested", actor.UserId, claim.InsurerId, claimId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, StaffRole? alsoAllowed, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false } && (active.Role is StaffRole.ClaimsReviewer || active.Role == alsoAllowed)
            ? transactions.RunAsync(actor.UserId, active.Id, work, cancellationToken)
            : throw new DomainRuleException("This is for the insurer's claims reviewers.");
}

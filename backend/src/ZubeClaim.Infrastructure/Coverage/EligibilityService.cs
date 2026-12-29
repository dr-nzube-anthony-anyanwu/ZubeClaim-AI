using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Coverage;

/// <summary>
/// Answers one provider's question about one person. A wrong number and a wrong birth date get the same answer,
/// so a provider cannot use this to discover who is insured.
/// </summary>
public sealed class EligibilityService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IEligibilityService
{
    public const int UnconfirmedLimit = 10;
    private static readonly TimeSpan UnconfirmedWindow = TimeSpan.FromMinutes(15);

    public Task<IReadOnlyList<PartnerView>> ListInsurersAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<PartnerView>>(actor, async (database, _) => await database.Database.SqlQuery<PartnerView>($"""
            SELECT id AS "Id", name AS "Name" FROM app.contract_partners() WHERE app.has_contract_today(id)
            """).OrderBy(p => p.Name).ToListAsync(cancellationToken), cancellationToken);

    public Task<EligibilityResult> CheckAsync(Actor actor, EligibilityQuestion question, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.Today(now);
        if (question.ServiceDate < today.AddYears(-1) || question.ServiceDate > today.AddDays(90))
        {
            throw new DomainRuleException("The service date must be within the last year or the next 90 days.");
        }

        var number = ServiceCode.Require(question.MemberNumber);
        var code = ServiceCode.Require(question.ServiceCode);

        return RunAsync(actor, async (database, provider) =>
        {
            var allowed = await database.Database
                .SqlQuery<bool>($"SELECT app.has_contract_today({question.InsurerId}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!allowed)
            {
                return new EligibilityResult(EligibilityStatus.NoContract);
            }

            // One provider's checks wait for each other, so many at once cannot slip past the limit.
            await database.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({provider.ToString()}, 3))", cancellationToken);
            var since = now - UnconfirmedWindow;
            var unconfirmed = await database.EligibilityChecks.CountAsync(
                c => c.ProviderId == provider && c.CheckedAt > since && c.Reason == CoverageReason.NotConfirmed, cancellationToken);
            if (unconfirmed >= UnconfirmedLimit)
            {
                return new EligibilityResult(EligibilityStatus.TooManyUnconfirmed);
            }

            var row = await database.Database.SqlQuery<CoverageRow>($"""
                SELECT contract_starts_on AS "ContractStartsOn", contract_ends_on AS "ContractEndsOn", enrollment_id AS "EnrollmentId",
                  enrolled_from AS "EnrolledFrom", enrolled_to AS "EnrolledTo", first_enrolled_on AS "FirstEnrolledOn",
                  plan_name AS "PlanName", plan_starts_on AS "PlanStartsOn", plan_ends_on AS "PlanEndsOn",
                  is_covered AS "IsCovered", price AS "Price", member_percent AS "MemberPercent", waiting_days AS "WaitingDays",
                  member_fixed AS "MemberFixed", benefit_id AS "BenefitId", units_left AS "UnitsLeft", amount_left AS "AmountLeft"
                FROM app.coverage_facts({question.InsurerId}, {number}, {question.DateOfBirth}, {question.ServiceDate}, {code})
                """).SingleOrDefaultAsync(cancellationToken);
            var decision = row is null
                ? new CoverageDecision(CoverageOutcome.Unknown, CoverageReason.NotConfirmed)
                : CoverageEvaluator.Evaluate(row.ToFacts(), question.ServiceDate);

            var check = EligibilityCheck.Record(provider, question.InsurerId, actor.UserId, row?.EnrollmentId,
                question.ServiceDate, code, decision, now);
            database.EligibilityChecks.Add(check);
            audit.Add("eligibility.checked", actor.UserId, provider, check.Id, decision.Reason is not CoverageReason.NotConfirmed);
            await database.SaveChangesAsync(cancellationToken);
            return new EligibilityResult(EligibilityStatus.Answered, new EligibilityAnswer(
                check.Id, decision.Outcome, decision.Reason, row?.PlanName, decision.MemberShare, check.ExpiresAt, decision.IsPartlyUsed));
        }, cancellationToken);
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Type: OrganizationType.Provider } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken)
            : throw new DomainRuleException("This is for provider staff.");

    private sealed record CoverageRow(
        DateOnly? ContractStartsOn, DateOnly? ContractEndsOn, Guid? EnrollmentId, DateOnly? EnrolledFrom, DateOnly? EnrolledTo,
        DateOnly? FirstEnrolledOn, string? PlanName, DateOnly? PlanStartsOn, DateOnly? PlanEndsOn,
        bool? IsCovered, decimal? Price, decimal? MemberPercent, int? WaitingDays, decimal? MemberFixed, Guid? BenefitId, int? UnitsLeft, decimal? AmountLeft)
    {
        public CoverageFacts ToFacts() => new(
            ContractStartsOn is { } contract ? new DatePeriod(contract, ContractEndsOn) : null,
            EnrolledFrom is { } from && PlanStartsOn is { } planFrom
                ? new EnrollmentFacts(new DatePeriod(from, EnrolledTo), FirstEnrolledOn ?? from, new DatePeriod(planFrom, PlanEndsOn))
                : null,
            IsCovered is { } covered ? new ServiceFacts(covered, Price!.Value, new MemberShare(MemberPercent!.Value, MemberFixed), WaitingDays!.Value,
                BenefitId is { } benefit ? new BenefitRoom(benefit, string.Empty, UnitsLeft, AmountLeft) : null) : null);
    }
}

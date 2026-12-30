using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Coverage;

/// <summary>
/// Answers one provider's question about one person. A wrong number and a wrong birth date get the same answer,
/// so a provider cannot use this to discover who is insured.
/// </summary>
public sealed class EligibilityService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock, IOptions<OverviewOptions> options) : IEligibilityService
{
    public const int UnconfirmedLimit = 10;
    private static readonly TimeSpan UnconfirmedWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan OverviewWindow = TimeSpan.FromHours(1);

    public Task<IReadOnlyList<PartnerView>> ListInsurersAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<PartnerView>>(actor, async (database, _) => await database.Database.SqlQuery<PartnerView>($"""
            SELECT id AS "Id", name AS "Name" FROM app.contract_partners() WHERE app.has_contract_today(id)
            """).OrderBy(p => p.Name).ToListAsync(cancellationToken), cancellationToken);

    public async Task<EligibilityResult> CheckAsync(Actor actor, EligibilityQuestion question, CancellationToken cancellationToken)
    {
        var code = ServiceCode.Require(question.ServiceCode);
        return await AskAsync(actor, new OverviewQuestion(question.InsurerId, question.MemberNumber, question.DateOfBirth, question.ServiceDate), code,
            status => new EligibilityResult(status),
            (_, check, row, decision) => Task.FromResult(new EligibilityResult(EligibilityStatus.Answered, new EligibilityAnswer(
                check.Id, decision.Outcome, decision.Reason, row?.PlanName, decision.MemberShare, check.ExpiresAt, decision.IsPartlyUsed,
                decision.Outcome is CoverageOutcome.Covered && row?.NeedsAuthorization is true))),
            cancellationToken);
    }

    public Task<OverviewResult> OverviewAsync(Actor actor, OverviewQuestion question, CancellationToken cancellationToken) =>
        AskAsync(actor, question, null, status => new OverviewResult(status), async (database, check, row, decision) =>
        {
            var covered = decision.Outcome is CoverageOutcome.Covered;
            // The function answers only for a question that this clinic has just recorded, about a confirmed person.
            var services = !covered ? [] : await database.Database.SqlQuery<ServiceRow>($"""
                SELECT code AS "Code", description AS "Description", category AS "Category", is_covered AS "IsCovered", price AS "Price", member_percent AS "MemberPercent",
                  member_fixed AS "MemberFixed", waiting_days AS "WaitingDays", benefit_id AS "BenefitId", benefit AS "Benefit", exclusions AS "Exclusions",
                  units_left AS "UnitsLeft", amount_left AS "AmountLeft", needs_authorization AS "NeedsAuthorization", part AS "Part",
                  asks_eye AS "AsksEye", frames_left AS "FramesLeft", lenses_left AS "LensesLeft", larger_id AS "LargerId", larger AS "Larger", larger_left AS "LargerLeft"
                FROM app.overview_services({check.Id})
                """).ToListAsync(cancellationToken);
            var facts = row?.ToFacts();
            return new OverviewResult(EligibilityStatus.Answered, new OverviewAnswer(check.Id, decision.Outcome, decision.Reason, row?.PlanName,
                covered ? row!.YearlyLimit : null, covered ? row!.YearlyLeft : null, check.ExpiresAt,
                [.. services.Select(s => s.Answer(facts!, question.ServiceDate)).OrderBy(s => s.Category).ThenBy(s => s.Description, StringComparer.Ordinal)]));
        }, cancellationToken);

    /// <summary>The same path for both kinds of question: contract, limits, one confirmed person, a record, then the answer.</summary>
    private Task<T> AskAsync<T>(Actor actor, OverviewQuestion question, string? code, Func<EligibilityStatus, T> refuse,
        Func<ZubeClaimDbContext, EligibilityCheck, CoverageRow?, CoverageDecision, Task<T>> answer, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.Today(now);
        if (question.ServiceDate < today.AddYears(-1) || question.ServiceDate > today.AddDays(90))
        {
            throw new DomainRuleException("The service date must be within the last year or the next 90 days.");
        }

        var number = ServiceCode.Require(question.MemberNumber);
        return RunAsync(actor, async (database, provider) =>
        {
            var allowed = await database.Database
                .SqlQuery<bool>($"SELECT app.has_contract_today({question.InsurerId}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!allowed)
            {
                return refuse(EligibilityStatus.NoContract);
            }

            // One provider's checks wait for each other, so many at once cannot slip past the limits.
            await database.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({provider.ToString()}, 3))", cancellationToken);
            var since = now - UnconfirmedWindow;
            if (await database.EligibilityChecks.CountAsync(c => c.ProviderId == provider && c.CheckedAt > since
                && c.Reason == CoverageReason.NotConfirmed, cancellationToken) >= UnconfirmedLimit)
            {
                return refuse(EligibilityStatus.TooManyUnconfirmed);
            }

            var hour = now - OverviewWindow;
            if (code is null && await database.EligibilityChecks.CountAsync(c => c.ProviderId == provider && c.CheckedAt > hour
                && c.ServiceCode == null, cancellationToken) >= options.Value.MostPerHour)
            {
                return refuse(EligibilityStatus.TooManyOverviews);
            }

            var row = await database.Database.SqlQueryRaw<CoverageRow>(SelectFacts + " FROM app.coverage_facts({0}, {1}, {2}, {3}, {4})",
                question.InsurerId, number, question.DateOfBirth, question.ServiceDate, code!).SingleOrDefaultAsync(cancellationToken);
            var decision = row is null
                ? new CoverageDecision(CoverageOutcome.Unknown, CoverageReason.NotConfirmed)
                : code is null
                    ? CoverageEvaluator.EvaluatePlan(row.ToFacts(), question.ServiceDate)
                    : CoverageEvaluator.Evaluate(row.ToFacts(), question.ServiceDate);

            var check = EligibilityCheck.Record(provider, question.InsurerId, actor.UserId, row?.EnrollmentId,
                question.ServiceDate, code, decision, now);
            database.EligibilityChecks.Add(check);
            audit.Add(code is null ? "eligibility.overview_opened" : "eligibility.checked", actor.UserId, provider, check.Id,
                decision.Reason is not CoverageReason.NotConfirmed);
            await database.SaveChangesAsync(cancellationToken);
            return await answer(database, check, row, decision);
        }, cancellationToken);
    }

    /// <summary>
    /// The same question for the patient of a visit, whom the clinic has already confirmed. It counts towards the limit of overviews,
    /// is recorded, and the patient sees it. Null: the person's enrollment is no longer the one of the visit.
    /// </summary>
    internal static async Task<(EligibilityStatus Status, EligibilityCheck? Check)> RecheckAsync(ZubeClaimDbContext database, Visit visit, Guid userId, int mostPerHour, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!await database.Database.SqlQuery<bool>($"SELECT app.has_contract_today({visit.InsurerId}) AS \"Value\"").SingleAsync(cancellationToken))
        {
            return (EligibilityStatus.NoContract, null);
        }

        await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({visit.ProviderId.ToString()}, 3))", cancellationToken);
        var hour = now - OverviewWindow;
        if (await database.EligibilityChecks.CountAsync(c => c.ProviderId == visit.ProviderId && c.CheckedAt > hour && c.ServiceCode == null, cancellationToken) >= mostPerHour)
        {
            return (EligibilityStatus.TooManyOverviews, null);
        }

        var row = await database.Database.SqlQueryRaw<CoverageRow>(SelectFacts + " FROM app.visit_coverage({0})", visit.Id).SingleOrDefaultAsync(cancellationToken);
        if (row?.EnrollmentId != visit.EnrollmentId)
        {
            throw new DomainRuleException("The patient's plan has changed. Check the coverage again with the member number, and start a new visit.");
        }

        var check = EligibilityCheck.Record(visit.ProviderId, visit.InsurerId, userId, row.EnrollmentId, visit.ServiceDate, null, CoverageEvaluator.EvaluatePlan(row.ToFacts(), visit.ServiceDate), now);
        database.EligibilityChecks.Add(check);
        return (EligibilityStatus.Answered, check);
    }

    private const string SelectFacts = """
        SELECT contract_starts_on AS "ContractStartsOn", contract_ends_on AS "ContractEndsOn", enrollment_id AS "EnrollmentId",
          enrolled_from AS "EnrolledFrom", enrolled_to AS "EnrolledTo", first_enrolled_on AS "FirstEnrolledOn",
          plan_name AS "PlanName", plan_starts_on AS "PlanStartsOn", plan_ends_on AS "PlanEndsOn",
          is_covered AS "IsCovered", price AS "Price", member_percent AS "MemberPercent", waiting_days AS "WaitingDays",
          member_fixed AS "MemberFixed", benefit_id AS "BenefitId", units_left AS "UnitsLeft", amount_left AS "AmountLeft",
          yearly_limit AS "YearlyLimit", yearly_left AS "YearlyLeft", needs_authorization AS "NeedsAuthorization", part AS "Part",
          frames_left AS "FramesLeft", lenses_left AS "LensesLeft", larger_id AS "LargerId", larger AS "Larger", larger_left AS "LargerLeft"
        """;

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Type: OrganizationType.Provider } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken)
            : throw new DomainRuleException("This is for provider staff.");

    private sealed record CoverageRow(
        DateOnly? ContractStartsOn, DateOnly? ContractEndsOn, Guid? EnrollmentId, DateOnly? EnrolledFrom, DateOnly? EnrolledTo,
        DateOnly? FirstEnrolledOn, string? PlanName, DateOnly? PlanStartsOn, DateOnly? PlanEndsOn,
        bool? IsCovered, decimal? Price, decimal? MemberPercent, int? WaitingDays, decimal? MemberFixed, Guid? BenefitId, int? UnitsLeft, decimal? AmountLeft,
        decimal? YearlyLimit, decimal? YearlyLeft, bool? NeedsAuthorization, string? Part, int? FramesLeft, int? LensesLeft, Guid? LargerId, string? Larger, decimal? LargerLeft)
    {
        public CoverageFacts ToFacts() => new(
            ContractStartsOn is { } contract ? new DatePeriod(contract, ContractEndsOn) : null,
            EnrolledFrom is { } from && PlanStartsOn is { } planFrom
                ? new EnrollmentFacts(new DatePeriod(from, EnrolledTo), FirstEnrolledOn ?? from, new DatePeriod(planFrom, PlanEndsOn))
                : null,
            IsCovered is { } covered ? new ServiceFacts(covered, Price!.Value, new MemberShare(MemberPercent!.Value, MemberFixed), WaitingDays!.Value,
                BenefitId is { } benefit ? new RoomRow(benefit, UnitsLeft, AmountLeft, FramesLeft, LensesLeft, LargerId, Larger, LargerLeft).ToRoom(string.Empty) : null,
                Part: Enum.Parse<GlassesPart>(Part!)) : null,
            YearlyLeft);
    }

    private sealed record ServiceRow(string Code, string Description, string Category, bool IsCovered, decimal Price, decimal MemberPercent, decimal? MemberFixed,
        int WaitingDays, Guid? BenefitId, string? Benefit, string? Exclusions, int? UnitsLeft, decimal? AmountLeft, bool NeedsAuthorization, string Part, bool AsksEye, int? FramesLeft, int? LensesLeft, Guid? LargerId, string? Larger, decimal? LargerLeft)
    {
        /// <summary>The same rules as for a single question, with the facts of this service.</summary>
        public OverviewService Answer(CoverageFacts person, DateOnly date)
        {
            var room = BenefitId is { } id ? new RoomRow(id, UnitsLeft, AmountLeft, FramesLeft, LensesLeft, LargerId, Larger, LargerLeft).ToRoom(Benefit!) : null;
            var part = Enum.Parse<GlassesPart>(Part);
            var facts = person with { Service = new ServiceFacts(IsCovered, Price, new MemberShare(MemberPercent, MemberFixed), WaitingDays, room, Part: part) };
            return new OverviewService(Code, Description, Enum.Parse<ServiceCategory>(Category), CoverageEvaluator.Evaluate(facts, date),
                Price, MemberPercent, MemberFixed, room, Exclusions, NeedsAuthorization, part, AsksEye);
        }
    }
}

/// <summary>Switches the overview off, or changes how many a clinic may open in an hour.</summary>
public sealed class OverviewOptions
{
    public bool Enabled { get; set; } = true;
    public int MostPerHour { get; set; } = 100;
}

using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;
using ZubeClaim.Infrastructure.Visits;

namespace ZubeClaim.Infrastructure.Portals;

/// <summary>Reads only the "my_" functions. No organization is set, so staff rights never mix with a member's own view.
/// Those functions answer about the person, or about one child if the database finds a valid link (ADR-038).</summary>
public sealed class MemberPortal(ActorTransaction transactions) : IMemberPortal
{
    private sealed record CoverageRow(Guid EnrollmentId, string Insurer, string MemberNumber, string MemberName, string PlanName,
        DateOnly StartsOn, DateOnly EndsOn, decimal AnnualLimit, decimal Used, decimal Held);
    private sealed record ServiceRow(Guid EnrollmentId, string Description, bool IsCovered, decimal MemberPercent, int WaitingDays,
        decimal? MemberFixed, string Category, string? Benefit, decimal? AmountLimit, int? Times, int? EveryMonths, string? Exclusions, bool NeedsAuthorization, string? Counting, int? MoneyMonths);
    private sealed record AuthorizationRow(Guid Id, string Clinic, string Insurer, DateOnly TreatmentDate, string State, string? Code, DateOnly? ValidUntil, string? Note, bool IsUsed, bool IsOver,
        DateTimeOffset RequestedAt);
    private sealed record AuthorizationLineRow(Guid AuthorizationId, string Description, int Quantity, int? Units, decimal? Allowed, decimal? MemberPays, string Eye);
    private sealed record QuotationRow(Guid Id, string Clinic, string Insurer, DateOnly ServiceDate, DateTimeOffset MadeAt, DateTimeOffset ValidUntil, bool IsCurrent, int? ChosenOption);
    private sealed record QuotationLineRow(Guid QuotationId, int Option, string Description, int Quantity, decimal Amount, string Eye, string Finding, decimal Allowed, decimal InsurerPays, decimal InsurerPaysIfAgreed);
    private sealed record ClaimLineRow(string Description, int Quantity, decimal Amount, string Eye);
    private sealed record BenefitRow(Guid EnrollmentId, string Name, decimal? AmountLimit, decimal? AmountLeft, int? Times, int? EveryMonths, int? UnitsLeft,
        DateOnly? FreeAgainOn, string? Exclusions, string Counting, int? MoneyMonths, bool IsLarger, int? FramesLeft, int? LensesLeft, string? Larger);
    private sealed record ClaimRow(Guid Id, string Clinic, string Insurer, string PlanName, DateOnly ServiceDate, string State, int Version, decimal Total, bool ClinicAccepted);
    private sealed record DecisionRow(int Number, string Outcome, string Reason, string? Note, decimal Submitted, decimal Allowed,
        decimal MemberPays, decimal InsurerPays, DateTimeOffset At);
    private sealed record StepRow(int Position, string State, bool ByMe, bool ByMember, bool ByGuardian, DateTimeOffset At);
    private sealed record ChildRow(Guid Id, string Name, string MemberNumber, string Insurer, string Relation, DateOnly LastDay);

    public Task<bool> IsMemberAsync(Guid userId, CancellationToken cancellationToken) =>
        transactions.RunAsync(userId, null, database => database.Database
            .SqlQuery<bool>($"SELECT EXISTS (SELECT FROM app.my_members()) AS \"Value\"").SingleAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<MyChildView>> ListChildrenAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyChildView>>(actor, null, async database => [.. (await database.Database.SqlQuery<ChildRow>($"""
            SELECT id AS "Id", name AS "Name", member_number AS "MemberNumber", insurer AS "Insurer", relation AS "Relation", last_day AS "LastDay" FROM app.my_children()
            """).ToListAsync(cancellationToken)).OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.MemberNumber, StringComparer.Ordinal)
            .Select(c => new MyChildView(c.Id, c.Name, c.MemberNumber, c.Insurer, Enum.Parse<GuardianRelation>(c.Relation), c.LastDay))], cancellationToken);

    public Task<IReadOnlyList<MyCoverageView>> ListCoverageAsync(Actor actor, Guid? childId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyCoverageView>>(actor, childId, async database =>
        {
            var rows = await database.Database.SqlQuery<CoverageRow>($"""
                SELECT enrollment_id AS "EnrollmentId", insurer AS "Insurer", member_number AS "MemberNumber", member_name AS "MemberName", plan_name AS "PlanName",
                  starts_on AS "StartsOn", ends_on AS "EndsOn", annual_limit AS "AnnualLimit", used AS "Used", held AS "Held" FROM app.my_coverage()
                """).ToListAsync(cancellationToken);
            var services = (await database.Database.SqlQuery<ServiceRow>($"""
                SELECT enrollment_id AS "EnrollmentId", description AS "Description", is_covered AS "IsCovered", member_percent AS "MemberPercent",
                  waiting_days AS "WaitingDays", member_fixed AS "MemberFixed", category AS "Category", benefit AS "Benefit", amount_limit AS "AmountLimit",
                  times AS "Times", every_months AS "EveryMonths", exclusions AS "Exclusions", needs_authorization AS "NeedsAuthorization",
                  counting AS "Counting", money_months AS "MoneyMonths" FROM app.my_services()
                """).ToListAsync(cancellationToken)).ToLookup(s => s.EnrollmentId);
            var benefits = (await database.Database.SqlQuery<BenefitRow>($"""
                SELECT enrollment_id AS "EnrollmentId", name AS "Name", amount_limit AS "AmountLimit", amount_left AS "AmountLeft", times AS "Times", every_months AS "EveryMonths",
                  units_left AS "UnitsLeft", free_again_on AS "FreeAgainOn", exclusions AS "Exclusions", counting AS "Counting", money_months AS "MoneyMonths",
                  is_larger AS "IsLarger", frames_left AS "FramesLeft", lenses_left AS "LensesLeft", larger AS "Larger" FROM app.my_benefits()
                """).ToListAsync(cancellationToken)).ToLookup(b => b.EnrollmentId);
            return [.. rows.OrderByDescending(r => r.StartsOn).Select(r => new MyCoverageView(r.EnrollmentId, r.Insurer, r.MemberNumber, r.MemberName,
                r.PlanName, r.StartsOn, r.EndsOn, r.AnnualLimit, r.Used, r.Held,
                [.. services[r.EnrollmentId].OrderBy(s => s.Description, StringComparer.Ordinal)
                    .Select(s => new MyServiceView(s.Description, s.IsCovered, s.MemberPercent, s.WaitingDays, s.MemberFixed,
                        Enum.Parse<ServiceCategory>(s.Category), s.Benefit, s.AmountLimit, s.Times, s.EveryMonths, s.Exclusions, s.NeedsAuthorization,
                        s.Counting is null ? null : Enum.Parse<BenefitCounting>(s.Counting), s.MoneyMonths))],
                [.. benefits[r.EnrollmentId].OrderBy(b => b.Name, StringComparer.Ordinal)
                    .Select(b => new MyBenefitView(b.Name, b.AmountLimit, b.AmountLeft, b.Times, b.EveryMonths, b.UnitsLeft, b.FreeAgainOn, b.Exclusions,
                        Enum.Parse<BenefitCounting>(b.Counting), b.MoneyMonths, b.IsLarger, b.FramesLeft, b.LensesLeft, b.Larger))]))];
        }, cancellationToken);

    public Task<IReadOnlyList<MyCoverCheckView>> ListChecksAsync(Actor actor, Guid? childId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyCoverCheckView>>(actor, childId, async database => await database.Database.SqlQuery<MyCoverCheckView>($"""
            SELECT clinic AS "Clinic", insurer AS "Insurer", at AS "At", all_benefits AS "AllBenefits" FROM app.my_cover_checks()
            """).ToListAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<MyAuthorizationView>> ListAuthorizationsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyAuthorizationView>>(actor, childId, async database =>
        {
            var rows = await database.Database.SqlQuery<AuthorizationRow>($"""
                SELECT id AS "Id", clinic AS "Clinic", insurer AS "Insurer", treatment_date AS "TreatmentDate", state AS "State", code AS "Code", valid_until AS "ValidUntil",
                  note AS "Note", is_used AS "IsUsed", is_over AS "IsOver", requested_at AS "RequestedAt" FROM app.my_authorizations()
                """).ToListAsync(cancellationToken);
            var lines = (await database.Database.SqlQuery<AuthorizationLineRow>($"""
                SELECT authorization_id AS "AuthorizationId", description AS "Description", quantity AS "Quantity", units AS "Units", allowed AS "Allowed",
                  member_pays AS "MemberPays", eye AS "Eye" FROM app.my_authorization_lines()
                """).ToListAsync(cancellationToken)).ToLookup(l => l.AuthorizationId);
            return [.. rows.OrderByDescending(r => r.RequestedAt).Select(r => new MyAuthorizationView(r.Id, r.Clinic, r.Insurer, r.TreatmentDate, Enum.Parse<AuthorizationState>(r.State),
                r.Code, r.ValidUntil, r.Note, r.IsUsed, r.IsOver, r.RequestedAt,
                [.. lines[r.Id].Select(l => new MyAuthorizationLineView(l.Description, l.Quantity, l.Units, l.Allowed, l.MemberPays, Enum.Parse<EyeSide>(l.Eye)))]))];
        }, cancellationToken);

    public Task<IReadOnlyList<MyQuotationView>> ListQuotationsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyQuotationView>>(actor, childId, async database =>
        {
            var rows = await database.Database.SqlQuery<QuotationRow>($"""
                SELECT id AS "Id", clinic AS "Clinic", insurer AS "Insurer", service_date AS "ServiceDate", made_at AS "MadeAt", valid_until AS "ValidUntil", is_current AS "IsCurrent",
                  chosen_option AS "ChosenOption" FROM app.my_quotations()
                """).ToListAsync(cancellationToken);
            var lines = (await database.Database.SqlQuery<QuotationLineRow>($"""
                SELECT quotation_id AS "QuotationId", option AS "Option", description AS "Description", quantity AS "Quantity", amount AS "Amount", eye AS "Eye", finding AS "Finding",
                  allowed AS "Allowed", insurer_pays AS "InsurerPays", insurer_pays_if_agreed AS "InsurerPaysIfAgreed" FROM app.my_quotation_lines()
                """).ToListAsync(cancellationToken)).ToLookup(l => l.QuotationId);
            return [.. rows.OrderByDescending(r => r.MadeAt).Select(r => new MyQuotationView(r.Id, r.Clinic, r.Insurer, r.ServiceDate, r.MadeAt, r.ValidUntil, r.IsCurrent, r.ChosenOption,
                QuotationService.Options(lines[r.Id], l => l.Option, l => new QuotedLineView(l.Description, l.Quantity, l.Amount, Enum.Parse<EyeSide>(l.Eye), Enum.Parse<CoverageReason>(l.Finding), l.Allowed, l.InsurerPays),
                    l => l.InsurerPaysIfAgreed)))];
        }, cancellationToken);

    public Task<IReadOnlyList<MyClaimSummary>> ListClaimsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MyClaimSummary>>(actor, childId, async database =>
            [.. (await ClaimsAsync(database, cancellationToken)).OrderByDescending(c => c.ServiceDate)], cancellationToken);

    public Task<MyClaimView?> GetClaimAsync(Actor actor, Guid? childId, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, childId, async database =>
        {
            if ((await ClaimsAsync(database, cancellationToken)).SingleOrDefault(c => c.Id == claimId) is not { } claim)
            {
                return null;
            }

            var lines = await database.Database.SqlQuery<ClaimLineRow>(
                $"SELECT description AS \"Description\", quantity AS \"Quantity\", amount AS \"Amount\", eye AS \"Eye\" FROM app.my_claim_lines({claimId})").ToListAsync(cancellationToken);
            var decisions = await database.Database.SqlQuery<DecisionRow>($"""
                SELECT number AS "Number", outcome AS "Outcome", reason AS "Reason", note AS "Note", submitted AS "Submitted", allowed AS "Allowed",
                  member_pays AS "MemberPays", insurer_pays AS "InsurerPays", at AS "At" FROM app.my_claim_decisions({claimId})
                """).ToListAsync(cancellationToken);
            var payments = await database.Database.SqlQuery<MyPaymentView>(
                $"SELECT is_reversal AS \"IsReversal\", amount AS \"Amount\", at AS \"At\" FROM app.my_claim_payments({claimId})").ToListAsync(cancellationToken);
            var steps = await database.Database.SqlQuery<StepRow>(
                $"SELECT step AS \"Position\", state AS \"State\", by_me AS \"ByMe\", by_member AS \"ByMember\", by_guardian AS \"ByGuardian\", at AS \"At\" FROM app.my_claim_steps({claimId})").ToListAsync(cancellationToken);
            return new MyClaimView(claim, [.. lines.Select(l => new MyClaimLineView(l.Description, l.Quantity, l.Amount, Enum.Parse<EyeSide>(l.Eye)))],
                [.. decisions.OrderBy(d => d.Number).Select(d => new MyDecisionView(d.Number, Enum.Parse<ClaimState>(d.Outcome), Enum.Parse<DecisionReason>(d.Reason),
                    d.Note, d.Submitted, d.Allowed, d.MemberPays, d.InsurerPays, d.At))],
                [.. payments.OrderBy(p => p.At)],
                [.. steps.OrderBy(s => s.Position).Select(s => new MyStepView(Enum.Parse<ClaimState>(s.State), s.ByMe, s.ByMember, s.ByGuardian, s.At))]);
        }, cancellationToken);

    public Task<bool> AppealAsync(Actor actor, Guid? childId, Guid claimId, int version, string reason, CancellationToken cancellationToken) =>
        RunAsync(actor, childId, async database =>
        {
            if ((await ClaimsAsync(database, cancellationToken)).SingleOrDefault(c => c.Id == claimId) is not { } claim)
            {
                return false;
            }

            if (claim.Version != version)
            {
                throw new ClaimConflictException("This claim changed. Reload it and try again.");
            }

            if (!ClaimSteps.MemberMayAppeal(claim.State))
            {
                throw new ClaimConflictException("This claim cannot be appealed right now.");
            }

            // The database locks the claim and checks all of this again.
            return await database.Database.SqlQuery<bool>(
                $"SELECT app.appeal_my_claim({claimId}, {version}, {PlainNote.Require(reason)}) AS \"Value\"").SingleAsync(cancellationToken);
        }, cancellationToken);

    private static async Task<List<MyClaimSummary>> ClaimsAsync(ZubeClaimDbContext database, CancellationToken cancellationToken) =>
        [.. (await database.Database.SqlQuery<ClaimRow>($"""
            SELECT id AS "Id", clinic AS "Clinic", insurer AS "Insurer", plan_name AS "PlanName", service_date AS "ServiceDate", state AS "State",
              version AS "Version", total AS "Total", clinic_accepted AS "ClinicAccepted" FROM app.my_claims()
            """).ToListAsync(cancellationToken)).Select(c => new MyClaimSummary(
                c.Id, c.Clinic, c.Insurer, c.PlanName, c.ServiceDate, Enum.Parse<ClaimState>(c.State), c.Version, c.Total, c.ClinicAccepted))];

    private Task<T> RunAsync<T>(Actor actor, Guid? childId, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        actor.UsedTwoSteps
            ? transactions.RunAsync(actor.UserId, null, work, cancellationToken, childId: childId)
            : throw new DomainRuleException("First set up two-step sign-in.");
}

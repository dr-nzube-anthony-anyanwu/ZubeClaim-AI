using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Infrastructure.Coverage;

/// <summary>One service of a person's plan with everything the calculation needs, as the clinic may know it: without decisions that wait for a second reviewer.</summary>
internal sealed record CareRow(DateOnly? ContractStartsOn, DateOnly? ContractEndsOn, DateOnly EnrolledFrom, DateOnly EnrolledTo, DateOnly FirstEnrolledOn, DateOnly PlanStartsOn, DateOnly PlanEndsOn,
    decimal YearlyLeft, string Code, bool IsCovered, decimal Price, decimal MemberPercent, decimal? MemberFixed, int WaitingDays, bool NeedsAuthorization, string Part,
    Guid? BenefitId, string? Benefit, int? UnitsLeft, decimal? AmountLeft, int? FramesLeft, int? LensesLeft, Guid? LargerId, string? Larger, decimal? LargerLeft)
{
    public const string Columns = """
        SELECT contract_starts_on AS "ContractStartsOn", contract_ends_on AS "ContractEndsOn", enrolled_from AS "EnrolledFrom", enrolled_to AS "EnrolledTo", first_enrolled_on AS "FirstEnrolledOn",
          plan_starts_on AS "PlanStartsOn", plan_ends_on AS "PlanEndsOn", yearly_left AS "YearlyLeft", code AS "Code", is_covered AS "IsCovered", price AS "Price", member_percent AS "MemberPercent",
          member_fixed AS "MemberFixed", waiting_days AS "WaitingDays", needs_authorization AS "NeedsAuthorization", part AS "Part", benefit_id AS "BenefitId", benefit AS "Benefit",
          units_left AS "UnitsLeft", amount_left AS "AmountLeft", frames_left AS "FramesLeft", lenses_left AS "LensesLeft", larger_id AS "LargerId", larger AS "Larger", larger_left AS "LargerLeft"
        """;

    /// <summary>Without a row for the code, the plan does not mention the service.</summary>
    public static CoverageFacts Facts(IReadOnlyDictionary<string, CareRow> plan, IPricedLine line, AuthorizedService? agreed)
    {
        var any = plan.Values.First();
        return new CoverageFacts(any.ContractStartsOn is { } from ? new DatePeriod(from, any.ContractEndsOn) : null,
            new EnrollmentFacts(new DatePeriod(any.EnrolledFrom, any.EnrolledTo), any.FirstEnrolledOn, new DatePeriod(any.PlanStartsOn, any.PlanEndsOn)),
            plan.TryGetValue(line.ServiceCode, out var s) ? new ServiceFacts(s.IsCovered, s.Price, new MemberShare(s.MemberPercent, s.MemberFixed), s.WaitingDays,
                s.BenefitId is { } id ? new RoomRow(id, s.UnitsLeft, s.AmountLeft, s.FramesLeft, s.LensesLeft, s.LargerId, s.Larger, s.LargerLeft).ToRoom(s.Benefit!) : null,
                agreed, s.NeedsAuthorization && agreed is null, Enum.Parse<GlassesPart>(s.Part)) : null);
    }
}

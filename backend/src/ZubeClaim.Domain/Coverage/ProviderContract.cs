namespace ZubeClaim.Domain.Coverage;

/// <summary>Lets one provider work with one insurer between two dates.</summary>
public sealed class ProviderContract
{
    private ProviderContract() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid ProviderId { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public DateOnly? EndsOn { get; private set; }

    public static ProviderContract Create(
        Guid insurerId, Guid providerId, DateOnly startsOn, DateOnly? endsOn, DateTimeOffset now)
    {
        DatePeriod.Create(startsOn, endsOn);
        return new ProviderContract
        {
            Id = Guid.CreateVersion7(now),
            InsurerId = insurerId,
            ProviderId = providerId,
            StartsOn = startsOn,
            EndsOn = endsOn,
        };
    }

    public void End(DateOnly endsOn) => EndsOn = DatePeriod.Create(StartsOn, endsOn).EndsOn;
}

/// <summary>Connects a member to one published plan version between two dates.</summary>
public sealed class Enrollment
{
    private Enrollment() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid PlanVersionId { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public DateOnly EndsOn { get; private set; }

    public static Enrollment Create(
        Guid insurerId, Guid memberId, PlanVersion version, DateOnly startsOn, DateOnly endsOn, DateTimeOffset now)
    {
        if (version.InsurerId != insurerId || version.Status is not PlanVersionStatus.Published)
        {
            throw new DomainRuleException("Choose a published plan version.");
        }

        return version.Period.Includes(DatePeriod.Create(startsOn, endsOn))
            ? new Enrollment
            {
                Id = Guid.CreateVersion7(now),
                InsurerId = insurerId,
                MemberId = memberId,
                PlanVersionId = version.Id,
                StartsOn = startsOn,
                EndsOn = endsOn,
            }
            : throw new DomainRuleException("The enrollment must stay within the plan version's dates.");
    }

    public void End(DateOnly endsOn)
    {
        if (endsOn > EndsOn)
        {
            throw new DomainRuleException("An enrollment can be shortened, not extended. Add a new enrollment instead.");
        }

        EndsOn = DatePeriod.Create(StartsOn, endsOn).EndsOn!.Value;
    }
}

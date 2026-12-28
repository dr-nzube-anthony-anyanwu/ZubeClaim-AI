using System.Text.RegularExpressions;

namespace ZubeClaim.Domain.Coverage;

public enum PlanVersionStatus
{
    Draft,
    Published,
}

public sealed class InsurancePlan
{
    private InsurancePlan() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public static InsurancePlan Create(Guid insurerId, string name, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        InsurerId = insurerId,
        Name = PlainText.Require(name, "plan name", 120),
        CreatedAt = now,
    };
}

/// <summary>One dated edition of a plan. Once published it never changes; corrections need a new version.</summary>
public sealed class PlanVersion
{
    private PlanVersion() { }

    public Guid Id { get; private set; }
    public Guid PlanId { get; private set; }
    public Guid InsurerId { get; private set; }
    public int Number { get; private set; }
    public PlanVersionStatus Status { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public DateOnly EndsOn { get; private set; }
    public decimal AnnualLimit { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    public DatePeriod Period => new(StartsOn, EndsOn);

    public static PlanVersion Draft(InsurancePlan plan, int number, DateOnly startsOn, DateOnly endsOn,
        decimal annualLimit, DateTimeOffset now)
    {
        DatePeriod.Create(startsOn, endsOn);
        return new PlanVersion
        {
            Id = Guid.CreateVersion7(now),
            PlanId = plan.Id,
            InsurerId = plan.InsurerId,
            Number = number,
            Status = PlanVersionStatus.Draft,
            StartsOn = startsOn,
            EndsOn = endsOn,
            AnnualLimit = Naira.Require(annualLimit, "annual limit"),
        };
    }

    public void RequireDraft()
    {
        if (Status is not PlanVersionStatus.Draft)
        {
            throw new DomainRuleException("A published version cannot be changed. Create a new version instead.");
        }
    }

    public void Publish(int services, DateTimeOffset now)
    {
        RequireDraft();
        if (services == 0)
        {
            throw new DomainRuleException("Add at least one service before publishing.");
        }

        Status = PlanVersionStatus.Published;
        PublishedAt = now;
    }
}

/// <summary>What one plan version says about one service: its price, whether it is covered, and the member's part.</summary>
public sealed class PlanService
{
    private PlanService() { }

    public Guid Id { get; private set; }
    public Guid PlanVersionId { get; private set; }
    public Guid InsurerId { get; private set; }
    public string Code { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public bool IsCovered { get; private set; }
    public decimal Price { get; private set; }
    public decimal MemberPercent { get; private set; }
    public int WaitingDays { get; private set; }

    public static PlanService Create(PlanVersion version, string code, string description, bool isCovered,
        decimal price, decimal memberPercent, int waitingDays, DateTimeOffset now)
    {
        version.RequireDraft();
        if (memberPercent is < 0 or > 100 || decimal.Round(memberPercent, 2) != memberPercent)
        {
            throw new DomainRuleException("The member's share must be between 0 and 100 percent.");
        }

        if (waitingDays is < 0 or > 730)
        {
            throw new DomainRuleException("The waiting period must be between 0 and 730 days.");
        }

        return new PlanService
        {
            Id = Guid.CreateVersion7(now),
            PlanVersionId = version.Id,
            InsurerId = version.InsurerId,
            Code = ServiceCode.Require(code),
            Description = PlainText.Require(description, "description", 200),
            IsCovered = isCovered,
            Price = Naira.Require(price, "price"),
            MemberPercent = memberPercent,
            WaitingDays = waitingDays,
        };
    }
}

public static partial class ServiceCode
{
    public static string Require(string code)
    {
        var clean = code.Trim().ToUpperInvariant();
        return Format().IsMatch(clean)
            ? clean
            : throw new DomainRuleException("A service code has 2 to 30 letters, digits or dashes.");
    }

    [GeneratedRegex(@"\A[A-Z0-9][A-Z0-9-]{1,29}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}

public static class PlainText
{
    public static string Require(string value, string name, int longest)
    {
        var text = value.Trim();
        return text.Length >= 2 && text.Length <= longest && !text.Any(char.IsControl)
            ? text
            : throw new DomainRuleException($"The {name} must have 2 to {longest} ordinary characters.");
    }
}

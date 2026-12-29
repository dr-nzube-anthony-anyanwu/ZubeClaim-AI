namespace ZubeClaim.Domain.Organizations;

public sealed class Organization
{
    private Organization() { }

    public Guid Id { get; private set; }
    public OrganizationType Type { get; private set; }
    public OrganizationStatus Status { get; private set; }
    public string DisplayName { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public static Organization Create(OrganizationType type, string displayName, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Type = type,
        Status = OrganizationStatus.Active,
        DisplayName = CleanName(displayName),
        CreatedAt = now,
    };

    public void Rename(string displayName) => DisplayName = CleanName(displayName);

    public void SetStatus(OrganizationStatus status)
    {
        if (Type is OrganizationType.Platform)
        {
            throw new DomainRuleException("The platform itself cannot be suspended.");
        }

        Status = status;
    }

    private static string CleanName(string value)
    {
        var name = value.Trim();
        return name.Length is >= 2 and <= 200 && !name.Any(char.IsControl)
            ? name
            : throw new DomainRuleException("The name must have 2 to 200 ordinary characters.");
    }
}

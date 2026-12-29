using System.Globalization;

namespace ZubeClaim.Domain.Organizations;

public enum AccessRequestState
{
    Waiting,
    Approved,
    Refused,

    /// <summary>Nobody answered in time. The personal details are gone.</summary>
    Expired,
}

/// <summary>How the operator made sure the organization is real and the person may act for it. The software cannot do this.</summary>
public enum VerificationMethod
{
    CalledPublicNumber,
    MetInPerson,
    OfficialRegister,
    KnownPartner,
}

public enum AccessRefusal
{
    CouldNotVerify,
    NotAnEyeCareOrInsuranceOrganization,
    AlreadyHasAccess,
    Incomplete,
}

/// <summary>
/// A wish for an account, sent by somebody we do not know. It gives no rights at all: only the platform operator can turn
/// it into an organization. The API reaches this table only through database functions (ADR-032).
/// </summary>
public sealed class AccessRequest
{
    private AccessRequest() { }

    public Guid Id { get; private set; }
    public OrganizationType Type { get; private set; }
    public string OrganizationName { get; private set; } = null!;
    public string? City { get; private set; }
    public string? ContactName { get; private set; }
    public string? JobTitle { get; private set; }
    public string? Email { get; private set; }
    public string? NormalizedEmail { get; private set; }
    public AccessRequestState State { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecidedBy { get; private set; }
    public VerificationMethod? Verification { get; private set; }
    public AccessRefusal? Refusal { get; private set; }
    public Guid? OrganizationId { get; private set; }
}

/// <summary>What the form may contain, cleaned. There is no role here: nobody can ask for one.</summary>
public sealed record AccessRequestForm(OrganizationType Type, string OrganizationName, string City, string ContactName, string JobTitle, string Email)
{
    public static AccessRequestForm Create(OrganizationType type, string organizationName, string city, string contactName,
        string jobTitle, string email, bool mayActForOrganization)
    {
        if (type is not (OrganizationType.Provider or OrganizationType.Insurer))
        {
            throw new DomainRuleException("Choose a clinic or hospital, or an HMO or insurer.");
        }

        if (!mayActForOrganization)
        {
            throw new DomainRuleException("Please confirm that you may act for this organization.");
        }

        return new AccessRequestForm(type, Clean(organizationName, "organization's name", 200), Clean(city, "city", 100),
            Clean(contactName, "contact name", 100), Clean(jobTitle, "job title", 100), Clean(email, "email", 256));
    }

    /// <summary>Invisible characters could make one name look like another, so they are refused.</summary>
    private static string Clean(string value, string what, int longest)
    {
        var text = value.Trim();
        return text.Length >= 2 && text.Length <= longest && !text.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is
            UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse)
            ? text
            : throw new DomainRuleException($"The {what} must have 2 to {longest} ordinary characters.");
    }
}

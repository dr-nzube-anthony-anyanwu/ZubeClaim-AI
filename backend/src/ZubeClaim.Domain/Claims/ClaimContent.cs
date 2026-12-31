using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Claims;

/// <summary>One edition of a claim's content. After it is submitted it never changes.</summary>
public sealed class ClaimRevision
{
    private ClaimRevision() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public int Number { get; private set; }
    public string? Note { get; private set; }
    public decimal Total { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public Guid? SubmittedBy { get; private set; }

    public static ClaimRevision Create(Guid claimId, int number, DateTimeOffset now, string? note = null, decimal total = 0) => new()
    {
        Id = Guid.CreateVersion7(now),
        ClaimId = claimId,
        Number = number,
        Note = note,
        Total = total,
    };

    public void SetContent(string? note, IReadOnlyCollection<ClaimLine> lines)
    {
        Note = string.IsNullOrWhiteSpace(note) ? null : PlainNote.Require(note);
        Total = Naira.Require(lines.Sum(line => line.Amount), "total");
    }

    public void Submit(int lines, Guid by, DateTimeOffset now)
    {
        if (lines == 0)
        {
            throw new DomainRuleException("Add at least one service before submitting.");
        }

        SubmittedAt = now;
        SubmittedBy = by;
    }
}

/// <summary>Which eye a service was for. A label only: it never raises a limit, and no measurement is stored.</summary>
public enum EyeSide
{
    NotStated,

    /// <summary>OD.</summary>
    Right,

    /// <summary>OS.</summary>
    Left,

    /// <summary>OU.</summary>
    Both,
    NotApplicable,
}

public static class Eyes
{
    public static bool IsNamed(this EyeSide eye) => eye is EyeSide.Right or EyeSide.Left or EyeSide.Both;

    /// <summary>Only right and left certainly do not overlap.</summary>
    public static bool Overlaps(this EyeSide one, EyeSide other) => (one, other) is not ((EyeSide.Right, EyeSide.Left) or (EyeSide.Left, EyeSide.Right));

    /// <summary>Whether an agreement for one eye covers a service on another. The database has the same rule (eye_fits).</summary>
    public static bool Fits(this EyeSide agreed, EyeSide other) =>
        agreed == other || agreed is EyeSide.NotStated || (agreed is EyeSide.NotApplicable && !other.IsNamed()) || (agreed is EyeSide.Both && other is (EyeSide.Right or EyeSide.Left));

    /// <summary>The same service for the same eye belongs on one line, with more pieces.</summary>
    public static void RequireOneLineEach(IEnumerable<IPricedLine> lines)
    {
        if (lines.Where(l => l.Eye.IsNamed()).GroupBy(l => (l.ServiceCode, l.Eye)).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new DomainRuleException($"{twice.Key.ServiceCode} is there twice for the same eye. Use one line and a higher quantity.");
        }
    }
}

/// <summary>A service with pieces and a price, on a claim or on a request for authorization.</summary>
public interface IPricedLine
{
    Guid Id { get; }
    string ServiceCode { get; }
    int Quantity { get; }
    decimal UnitPrice { get; }
    decimal Amount { get; }
    EyeSide Eye { get; }
}

public sealed class ClaimLine : IPricedLine
{
    public const int Most = 50;

    private ClaimLine() { }

    public Guid Id { get; private set; }
    public Guid RevisionId { get; private set; }
    public int Position { get; private set; }
    public string ServiceCode { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    /// <summary>Always worked out here, never accepted from the browser.</summary>
    public decimal Amount { get; private set; }
    public EyeSide Eye { get; private set; }

    /// <summary>Only needed when two linked authorizations fit this service. The clinic chooses; the system never guesses.</summary>
    public Guid? AuthorizationId { get; private set; }

    public static ClaimLine Create(Guid revisionId, int position, string serviceCode, string description,
        int quantity, decimal unitPrice, DateTimeOffset now, EyeSide eye = EyeSide.NotStated, Guid? authorizationId = null)
    {
        if (quantity is < 1 or > 1000)
        {
            throw new DomainRuleException("The quantity must be between 1 and 1,000.");
        }

        var price = Naira.Require(unitPrice, "price");
        return new ClaimLine
        {
            Id = Guid.CreateVersion7(now),
            RevisionId = revisionId,
            Position = position,
            ServiceCode = Coverage.ServiceCode.Require(serviceCode),
            Description = PlainText.Require(description, "description", 200),
            Quantity = quantity,
            UnitPrice = price,
            Amount = Naira.Require(price * quantity, "amount"),
            Eye = eye,
            AuthorizationId = authorizationId,
        };
    }

    public ClaimLine CopyTo(Guid revisionId, DateTimeOffset now) =>
        Create(revisionId, Position, ServiceCode, Description, Quantity, UnitPrice, now, Eye, AuthorizationId);
}

/// <summary>Longer text written by a person. Line breaks are allowed, other control characters are not.</summary>
public static class PlainNote
{
    public static string Require(string value)
    {
        var text = value.Trim();
        return text.Length is >= 5 and <= 1000 && !text.Any(c => char.IsControl(c) && c is not ('\n' or '\r'))
            ? text
            : throw new DomainRuleException("The explanation must have 5 to 1,000 ordinary characters.");
    }
}

/// <summary>History that both sides can read. It is only ever added to.</summary>
public sealed class ClaimEvent
{
    private ClaimEvent() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }

    /// <summary>The claim's version after this step. History is sorted by it, because a computer's clock can jump back.</summary>
    public int ClaimVersion { get; private set; }
    public ClaimState? From { get; private set; }
    public ClaimState To { get; private set; }
    public int Revision { get; private set; }
    public string? Note { get; private set; }
    public Guid ActorId { get; private set; }

    /// <summary>True when the insured person took this step, not the clinic or the insurer.</summary>
    public bool ByMember { get; private set; }

    /// <summary>True when a parent or guardian did it for a child. Then ByMember is true as well.</summary>
    public bool ByGuardian { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static ClaimEvent Record(Claim claim, ClaimState? from, Guid actorId, string? note, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ClaimId = claim.Id,
        ClaimVersion = claim.Version,
        From = from,
        To = claim.State,
        Revision = claim.CurrentRevision,
        Note = note,
        ActorId = actorId,
        At = now,
    };
}

/// <summary>Tells an organization that a claim or an authorization needs attention. It holds no patient or medical detail.</summary>
public sealed class Notice
{
    private Notice() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid? ClaimId { get; private set; }
    public ClaimState? State { get; private set; }
    public Guid? AuthorizationId { get; private set; }
    public AuthorizationState? AuthorizationState { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    public static Notice Create(Guid organizationId, Claim claim, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        OrganizationId = organizationId,
        ClaimId = claim.Id,
        State = claim.State,
        CreatedAt = now,
    };

    public static Notice Create(Guid organizationId, TreatmentAuthorization authorization, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        OrganizationId = organizationId,
        AuthorizationId = authorization.Id,
        AuthorizationState = authorization.State,
        CreatedAt = now,
    };

    public void Read(DateTimeOffset now) => ReadAt ??= now;
}

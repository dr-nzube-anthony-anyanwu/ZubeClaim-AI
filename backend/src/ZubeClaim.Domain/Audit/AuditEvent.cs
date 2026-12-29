namespace ZubeClaim.Domain.Audit;

/// <summary>Who did what, to which record, and whether it worked. It never holds names, emails or secrets.
/// Detail is only for settings, such as an old and a new amount.</summary>
public sealed class AuditEvent
{
    private AuditEvent() { }

    public Guid Id { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Guid? ActorId { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public string Action { get; private set; } = null!;
    public Guid? SubjectId { get; private set; }
    public bool Succeeded { get; private set; }
    public string RequestId { get; private set; } = null!;
    public string? Detail { get; private set; }

    public static AuditEvent Create(string action, bool succeeded, Guid? actorId, Guid? organizationId,
        Guid? subjectId, string requestId, DateTimeOffset now, string? detail = null) => new()
        {
            Id = Guid.CreateVersion7(now),
            At = now,
            Action = action,
            Succeeded = succeeded,
            ActorId = actorId,
            OrganizationId = organizationId,
            SubjectId = subjectId,
            RequestId = requestId,
            Detail = detail,
        };
}

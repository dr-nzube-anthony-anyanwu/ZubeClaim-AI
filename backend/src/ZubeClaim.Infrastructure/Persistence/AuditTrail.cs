using Microsoft.AspNetCore.Http;
using ZubeClaim.Domain.Audit;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>Adds an audit entry to the current transaction, so the change and its record succeed or fail together.</summary>
public sealed class AuditTrail(ZubeClaimDbContext database, IHttpContextAccessor http, TimeProvider clock)
{
    public void Add(string action, Guid? actorId, Guid? organizationId, Guid? subjectId, bool succeeded = true, string? detail = null) =>
        database.AuditEvents.Add(AuditEvent.Create(action, succeeded, actorId, organizationId, subjectId,
            http.HttpContext?.TraceIdentifier ?? "none", clock.GetUtcNow(), detail));
}

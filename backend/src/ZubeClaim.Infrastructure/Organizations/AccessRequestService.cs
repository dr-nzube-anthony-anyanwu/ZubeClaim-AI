using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Intelligence;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Organizations;

/// <summary>Our program cannot read or write the table itself. Every step is a database function that checks who is asking.</summary>
public sealed class AccessRequestService(ActorTransaction transactions, OrganizationService organizations, AuditTrail audit,
    ILookupNormalizer normalizer) : IAccessRequestService
{
    private sealed record Held(string Type, string OrganizationName, string Email);
    private sealed record Row(Guid Id, string Type, string OrganizationName, string? City, string? ContactName, string? JobTitle, string? Email,
        string State, DateTimeOffset CreatedAt, DateTimeOffset? DecidedAt, string? Verification, string? Refusal, string? SimilarName);

    public Task<bool> SendAsync(AccessRequestForm form, CancellationToken cancellationToken) =>
        transactions.RunAsync(null, null, async database =>
        {
            var stored = await database.Database.SqlQuery<bool>($"""
                SELECT app.request_access({form.Type.ToString()}, {form.OrganizationName}, {form.City}, {form.ContactName}, {form.JobTitle}, {form.Email},
                  {normalizer.NormalizeEmail(form.Email)}) AS "Value"
                """).SingleAsync(cancellationToken);
            return stored;
        }, cancellationToken);

    public Task<IReadOnlyList<AccessRequestView>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<AccessRequestView>>(actor, async (database, _) =>
        {
            var rows = await database.Database.SqlQuery<Row>($"""
                SELECT id AS "Id", type AS "Type", organization_name AS "OrganizationName", city AS "City", contact_name AS "ContactName", job_title AS "JobTitle",
                  email AS "Email", state AS "State", created_at AS "CreatedAt", decided_at AS "DecidedAt", verification AS "Verification", refusal AS "Refusal",
                  similar_name AS "SimilarName"
                FROM app.access_request_list()
                """).ToListAsync(cancellationToken);
            return [.. rows.Select(r => new AccessRequestView(r.Id, Enum.Parse<OrganizationType>(r.Type), r.OrganizationName, r.City, r.ContactName, r.JobTitle,
                r.Email, Enum.Parse<AccessRequestState>(r.State), r.CreatedAt, r.DecidedAt, Parse<VerificationMethod>(r.Verification), Parse<AccessRefusal>(r.Refusal), r.SimilarName))];
        }, cancellationToken);

    public Task<bool> ApproveAsync(Actor actor, Guid requestId, VerificationMethod verification, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, _) =>
        {
            if (await HoldAsync(database, requestId, cancellationToken) is not { } request)
            {
                return false;
            }

            var created = await organizations.AddAsync(database, actor, Enum.Parse<OrganizationType>(request.Type), request.OrganizationName,
                request.Email, verification, cancellationToken);
            var approved = await database.Database.SqlQuery<bool>(
                $"SELECT COALESCE(app.approve_access_request({requestId}, {created.Id}, {verification.ToString()}), false) AS \"Value\"").SingleAsync(cancellationToken);
            return approved ? true : throw new InvalidOperationException("The request could not be approved."); // undoes everything above
        }, cancellationToken);

    public Task<bool> RefuseAsync(Actor actor, Guid requestId, AccessRefusal reason, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, platform) =>
        {
            if (await HoldAsync(database, requestId, cancellationToken) is null)
            {
                return false;
            }

            audit.Add("organization.request_refused", actor.UserId, platform, requestId, detail: reason.ToString());
            await database.SaveChangesAsync(cancellationToken);
            return await database.Database.SqlQuery<bool>(
                $"SELECT COALESCE(app.refuse_access_request({requestId}, {reason.ToString()}), false) AS \"Value\"").SingleAsync(cancellationToken);
        }, cancellationToken);

    private static async Task<Held?> HoldAsync(ZubeClaimDbContext database, Guid requestId, CancellationToken cancellationToken) =>
        (await database.Database.SqlQuery<Held>(
            $"SELECT type AS \"Type\", organization_name AS \"OrganizationName\", email AS \"Email\" FROM app.hold_access_request({requestId})").ToListAsync(cancellationToken)).SingleOrDefault();

    private static T? Parse<T>(string? value) where T : struct, Enum => value is null ? null : Enum.Parse<T>(value);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Role: StaffRole.PlatformOperator } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken)
            : throw new DomainRuleException("This is for the platform operator.");
}

/// <summary>Removes the personal details of old requests once an hour, whether or not anybody opens the page.</summary>
public sealed class AccessRequestCleaner(WorkerDatabase database) : BackgroundService
{
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var command = database.Source!.CreateCommand("SELECT app.clean_access_requests()");
        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (database.Source is not null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is NpgsqlException or TimeoutException or InvalidOperationException)
            {
                // The database is away. The API reports that itself; the next hour tries again.
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Outside;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Outside;
using ServiceLine = ZubeClaim.Domain.Outside.OutsideService;

namespace ZubeClaim.Api.Endpoints;

public sealed record OutsideInsurerRequest([property: Required, StringLength(100)] string Name);
public sealed record OutsideServiceRequest([property: Required, StringLength(200)] string Description, [property: Range(1, 1000)] int Quantity, EyeSide Eye = EyeSide.NotStated);
public sealed record OutsideRequest(Guid InsurerId, [property: Required, StringLength(30)] string PatientNumber, [property: Required, StringLength(12)] string Initials, DateOnly ServiceDate,
    [property: Required, EnumDataType(typeof(OutsideAnswer))] OutsideAnswer? Answer, [property: Required, EnumDataType(typeof(OutsideWay))] OutsideWay? Way,
    [property: Required, StringLength(100)] string AnsweredBy, DateTimeOffset AnsweredAt, [property: StringLength(40)] string? Reference,
    [property: RegularExpression(Money.Pattern)] string? Amount, DateOnly? ValidUntil, [property: Required, MaxLength(ServiceLine.Most)] IReadOnlyList<OutsideServiceRequest> Services,
    DateTimeOffset? AskedAt = null, [property: EnumDataType(typeof(OutsideRefusal))] OutsideRefusal? Refusal = null);
public sealed record OutsideCheckRequest(int Version, [property: Required, EnumDataType(typeof(OutsideCheck))] OutsideCheck? How, [property: StringLength(100)] string? SpokeTo, DateTimeOffset? SpokeAt);
public sealed record OutsideReasonRequest(int Version, [property: Required, StringLength(500)] string Reason);

public sealed record OutsideSummaryResponse(Guid Id, string Insurer, string PatientNumber, string Initials, DateOnly ServiceDate, OutsideAnswer Answer, OutsideWay Way,
    string Amount, DateOnly? ValidUntil, OutsideState State, OutsideCheck? CheckedHow, bool IsOver, bool HasDocument, bool ICanCheck, DateTimeOffset RecordedAt);
public sealed record OutsideResponse(OutsideSummaryResponse Summary, string AnsweredBy, DateTimeOffset AnsweredAt, string? Reference, string RecordedBy, string? Reason, int Version,
    bool CanTakeFiles, IReadOnlyList<OutsideServiceView> Services, IReadOnlyList<OutsideFileView> Files, IReadOnlyList<OutsideEventView> History,
    DateTimeOffset? AskedAt, OutsideRefusal? Refusal);

/// <summary>What a clinic wrote down about insurers that do not use ZubeClaim. Nothing here is sent anywhere, and nothing here is an approval.</summary>
public sealed class OutsideEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var insurers = endpoints.MapGroup("/api/v1/outside-insurers").RequireAuthorization(Policies.InsuranceDesk);
        insurers.MapGet("/", async (IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListInsurersAsync(actors.Current!, cancel)));
        var manage = endpoints.MapGroup("/api/v1/outside-insurers").RequireAuthorization(Policies.OrganizationAdministrator, Policies.InsuranceDesk);
        manage.MapPost("/", async (OutsideInsurerRequest request, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            TypedResults.Created((string?)null, new CreatedResponse(await service.AddInsurerAsync(actors.Current!, request.Name, cancel))));
        manage.MapPost("/{id:guid}/close", async (Guid id, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            Done(await service.CloseInsurerAsync(actors.Current!, id, cancel)));

        const string root = "/api/v1/outside-records";
        var records = endpoints.MapGroup(root).RequireAuthorization(Policies.InsuranceDesk);
        records.MapGet("/", async (IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListAsync(actors.Current!, cancel)).Select(Describe)));
        records.MapGet("/{id:guid}", async Task<Results<Ok<OutsideResponse>, NotFound>> (Guid id, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is { } r
                ? TypedResults.Ok(new OutsideResponse(Describe(r.Summary), r.AnsweredBy, r.AnsweredAt, r.Reference, r.RecordedBy, r.Reason, r.Version, r.CanTakeFiles, r.Services, r.Files, r.History, r.AskedAt, r.Refusal))
                : TypedResults.NotFound());
        records.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound>> (OutsideRequest request, [FromHeader(Name = "Idempotency-Key")] Guid key,
            IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            await service.RecordAsync(actors.Current!, request.InsurerId, key, new OutsideFacts(request.PatientNumber, request.Initials, request.ServiceDate, request.Answer!.Value, request.Way!.Value,
                request.AnsweredBy, request.AnsweredAt.ToUniversalTime(), request.Reference, string.IsNullOrEmpty(request.Amount) ? 0 : Money.Read(request.Amount), request.ValidUntil,
                request.AskedAt?.ToUniversalTime(), request.Refusal),
                [.. request.Services.Select(s => new NewOutsideService(s.Description, s.Quantity, s.Eye))], cancel) is { } id
                ? TypedResults.Created($"{root}/{id}", new CreatedResponse(id))
                : TypedResults.NotFound());
        records.MapPost("/{id:guid}/check", async (Guid id, OutsideCheckRequest request, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            Done(await service.CheckAsync(actors.Current!, id, request.Version, request.How!.Value, request.SpokeTo, request.SpokeAt?.ToUniversalTime(), cancel)));
        records.MapPost("/{id:guid}/doubt", async (Guid id, OutsideReasonRequest request, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            Done(await service.DoubtAsync(actors.Current!, id, request.Version, request.Reason, cancel)));
        records.MapPost("/{id:guid}/end", async (Guid id, OutsideReasonRequest request, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            Done(await service.EndAsync(actors.Current!, id, request.Version, request.Reason, cancel)));

        records.MapPost("/{id:guid}/files", async Task<Results<Created<OutsideFileView>, NotFound, ProblemHttpResult>> (Guid id, [FromQuery, Required, StringLength(255)] string name, HttpRequest request,
            IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            await Uploads.ReadAsync(request, cancel) is not { } content ? TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge)
            : await service.AddFileAsync(actors.Current!, id, name, content, cancel) is { } file ? TypedResults.Created((string?)null, file) : TypedResults.NotFound())
            .WithMetadata(new RequestSizeLimitAttribute(ClaimDocument.LargestBytes)).RequireRateLimiting(RateLimits.Uploads);
        records.MapPost("/{id:guid}/files/{fileId:guid}/scan", async Task<Results<Ok<ScanResponse>, NotFound>> (Guid id, Guid fileId, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            await service.ScanFileAsync(actors.Current!, id, fileId, cancel) is { } scan ? TypedResults.Ok(new ScanResponse(scan)) : TypedResults.NotFound()).RequireRateLimiting(RateLimits.Uploads);
        records.MapDelete("/{id:guid}/files/{fileId:guid}", async (Guid id, Guid fileId, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            Done(await service.RemoveFileAsync(actors.Current!, id, fileId, cancel)));
        // Always a download, never shown inside our own pages, so a hostile file cannot act as our site.
        records.MapGet("/{id:guid}/files/{fileId:guid}/content", async Task<Results<FileContentHttpResult, NotFound>> (Guid id, Guid fileId, IActorAccessor actors, IOutsideService service, CancellationToken cancel) =>
            await service.OpenFileAsync(actors.Current!, id, fileId, cancel) is { } file ? TypedResults.File(file.Bytes, file.ContentType, file.FileName) : TypedResults.NotFound());
    }

    private static OutsideSummaryResponse Describe(OutsideSummary s) => new(s.Id, s.Insurer, s.PatientNumber, s.Initials, s.ServiceDate, s.Answer, s.Way, Money.Write(s.Amount),
        s.ValidUntil, s.State, s.CheckedHow, s.IsOver, s.HasDocument, s.ICanCheck, s.RecordedAt);

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}

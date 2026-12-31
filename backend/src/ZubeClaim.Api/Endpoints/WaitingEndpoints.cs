using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Api.Endpoints;

public sealed record TreatedRequest([property: Required, EnumDataType(typeof(TreatedReason))] TreatedReason? Reason, DateOnly TreatedOn);
public sealed record WithdrawRequest(int Version, [property: Required, StringLength(1000)] string Reason);
public sealed record WithdrawResponse(bool IsWithdrawn);
public sealed record AgreeRequest(int Version, bool Agreed);
public sealed record AnswerTimeRequest([property: Range(1, AnswerTime.MostHours)] int Hours, [property: Range(2, 30)] int LateDays);

/// <summary>Waiting for an insurer: treatment without an answer, files on a request, withdrawing an approval, and the insurer's own time.</summary>
public sealed class WaitingEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        const string root = "/api/v1/authorizations/{id:guid}";
        var clinic = endpoints.MapGroup(root).RequireAuthorization(Policies.InsuranceDesk);
        clinic.MapPost("/treated", async (Guid id, TreatedRequest request, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            Done(await service.NoteTreatedAsync(actors.Current!, id, request.Reason!.Value, request.TreatedOn, cancel)));
        clinic.MapPost("/treated/{noteId:guid}/revoke", async (Guid id, Guid noteId, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            Done(await service.RevokeNoteAsync(actors.Current!, id, noteId, cancel)));
        clinic.MapPost("/files", async Task<Results<Created<AuthorizationFileView>, NotFound, ProblemHttpResult>> (Guid id, [FromQuery, Required, StringLength(255)] string name, HttpRequest request,
            IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            await Uploads.ReadAsync(request, cancel) is not { } content ? TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge)
            : await service.AddFileAsync(actors.Current!, id, name, content, cancel) is { } file ? TypedResults.Created((string?)null, file) : TypedResults.NotFound())
            .WithMetadata(new RequestSizeLimitAttribute(ClaimDocument.LargestBytes)).RequireRateLimiting(RateLimits.Uploads);
        clinic.MapPost("/files/{fileId:guid}/scan", async Task<Results<Ok<ScanResponse>, NotFound>> (Guid id, Guid fileId, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            await service.ScanFileAsync(actors.Current!, id, fileId, cancel) is { } scan ? TypedResults.Ok(new ScanResponse(scan)) : TypedResults.NotFound()).RequireRateLimiting(RateLimits.Uploads);
        clinic.MapDelete("/files/{fileId:guid}", async (Guid id, Guid fileId, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            Done(await service.RemoveFileAsync(actors.Current!, id, fileId, cancel)));
        // Always a download, never shown inside our own pages, so a hostile file cannot act as our site.
        endpoints.MapGet(root + "/files/{fileId:guid}/content", async Task<Results<FileContentHttpResult, NotFound>> (Guid id, Guid fileId, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            await service.OpenFileAsync(actors.Current!, id, fileId, cancel) is { } file ? TypedResults.File(file.Bytes, file.ContentType, file.FileName) : TypedResults.NotFound())
            .RequireAuthorization(Policies.InsurerOrInsuranceDesk);

        var review = endpoints.MapGroup(root).RequireAuthorization(Policies.ClaimsReviewer);
        review.MapPost("/withdraw", async Task<Results<Ok<WithdrawResponse>, NotFound>> (Guid id, WithdrawRequest request, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            await service.WithdrawAsync(actors.Current!, id, request.Version, request.Reason, cancel) is { } done ? TypedResults.Ok(new WithdrawResponse(done)) : TypedResults.NotFound());
        review.MapPost("/withdraw/answer", async (Guid id, AgreeRequest request, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            Done(await service.AnswerWithdrawalAsync(actors.Current!, id, request.Version, request.Agreed, cancel)));

        endpoints.MapGet("/api/v1/insurer-settings/answer-time", async (IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.GetAnswerTimeAsync(actors.Current!, cancel))).RequireAuthorization(Policies.InsurerStaff);
        endpoints.MapPost("/api/v1/insurer-settings/answer-time", async (AnswerTimeRequest request, IActorAccessor actors, IWaitingService service, CancellationToken cancel) =>
        {
            await service.SetAnswerTimeAsync(actors.Current!, request.Hours, request.LateDays, cancel);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.InsurerAdministrator);
    }

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}

using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Work;
using ZubeClaim.Domain.Work;

namespace ZubeClaim.Api.Endpoints;

public sealed record PassWorkRequest(Guid ColleagueId);

/// <summary>For every duty of a clinic. The answers hold no reasons, notes, documents or amounts.</summary>
public sealed class WorkEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var work = endpoints.MapGroup("/api/v1/work").RequireAuthorization(Policies.ClinicDuty);
        work.MapGet("/", async (IActorAccessor actors, IWorkService service, CancellationToken cancel) => TypedResults.Ok(await service.ListAsync(actors.Current!, cancel)));
        work.MapGet("/colleagues/{kind}", async (WorkKind kind, IActorAccessor actors, IWorkService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListColleaguesAsync(actors.Current!, kind, cancel)));
        work.MapPost("/{kind}/{id:guid}/take", async (WorkKind kind, Guid id, IActorAccessor actors, IWorkService service, CancellationToken cancel) =>
            Done(await service.TakeAsync(actors.Current!, kind, id, cancel)));
        work.MapPost("/{kind}/{id:guid}/give-back", async (WorkKind kind, Guid id, IActorAccessor actors, IWorkService service, CancellationToken cancel) =>
            Done(await service.GiveBackAsync(actors.Current!, kind, id, cancel)));
        work.MapPost("/{kind}/{id:guid}/pass", async (WorkKind kind, Guid id, PassWorkRequest request, IActorAccessor actors, IWorkService service, CancellationToken cancel) =>
            Done(await service.PassAsync(actors.Current!, kind, id, request.ColleagueId, cancel)));
    }

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}

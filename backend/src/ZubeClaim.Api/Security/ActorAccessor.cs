using ZubeClaim.Application.Security;

namespace ZubeClaim.Api.Security;

/// <summary>Holds the actor confirmed by SessionCookie for this request.</summary>
public sealed class ActorAccessor(IHttpContextAccessor http) : IActorAccessor
{
    private static readonly object Key = new();

    public Actor? Current => http.HttpContext?.Items[Key] as Actor;

    public static void Set(HttpContext context, Actor actor) => context.Items[Key] = actor;
}

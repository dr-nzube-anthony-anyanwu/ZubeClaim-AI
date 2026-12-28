namespace ZubeClaim.Application.Organizations;

/// <summary>Sends the secret link. Locally it writes a private file; a real email service would replace it.</summary>
public interface IInvitationDelivery
{
    Task DeliverAsync(Guid invitationId, string email, string organizationName, string token, CancellationToken cancellationToken);
    Task DeliverResetAsync(Guid resetId, string email, string token, CancellationToken cancellationToken);
}

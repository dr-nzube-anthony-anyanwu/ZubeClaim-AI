using Microsoft.Extensions.Options;
using ZubeClaim.Application.Organizations;

namespace ZubeClaim.Infrastructure.Organizations;

public sealed class InvitationOptions
{
    /// <summary>A private folder outside the repository. When empty, invitations cannot be sent.</summary>
    public string? OutboxDirectory { get; set; }

    public string WebAddress { get; set; } = "https://localhost:3071";
}

/// <summary>
/// Local stand-in for email (owner decision, Phase 02). Each invitation becomes one file that only the owner can
/// read. The secret follows "#", a part of the address that browsers never send to a server, so it stays out of logs.
/// </summary>
public sealed class FileInvitationDelivery(IOptions<InvitationOptions> options) : IInvitationDelivery
{
    public Task DeliverAsync(Guid invitationId, string email, string organizationName, string token,
        CancellationToken cancellationToken) => WriteAsync(invitationId, $"""
            To: {email}
            You are invited to join {organizationName}.
            Open this link within 3 days. It works once:
            {options.Value.WebAddress}/invitation#{token}

            """, cancellationToken);

    public Task DeliverResetAsync(Guid resetId, string email, string token, CancellationToken cancellationToken) =>
        WriteAsync(resetId, $"""
            To: {email}
            Your administrator asked us to reset your ZubeClaim AI sign-in.
            Open this link within 1 hour. It works once:
            {options.Value.WebAddress}/reset#{token}
            If you did not expect this, tell your administrator and do not open it.

            """, cancellationToken);

    private async Task WriteAsync(Guid id, string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.OutboxDirectory))
        {
            throw new InvalidOperationException("No invitation delivery is configured.");
        }

        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Private invitation files need Linux file permissions.");
        }

        var folder = Directory.CreateDirectory(options.Value.OutboxDirectory,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        await using var file = new FileStream(Path.Combine(folder.FullName, $"{id:N}.txt"), new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
        });
        await using var writer = new StreamWriter(file);
        await writer.WriteAsync(text.AsMemory(), cancellationToken);
    }
}

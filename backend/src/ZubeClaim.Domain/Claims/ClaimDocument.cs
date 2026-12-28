namespace ZubeClaim.Domain.Claims;

public enum ScanStatus
{
    /// <summary>Not scanned yet. Nobody can open it, including the person who sent it.</summary>
    Waiting,
    Clean,
    Infected,
}

public sealed class ClaimDocument
{
    public const int MostPerClaim = 10;
    public const int LargestBytes = 10 * 1024 * 1024;

    private ClaimDocument() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid RevisionId { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public int Size { get; private set; }
    public byte[] Sha256 { get; private set; } = null!;
    public ScanStatus Scan { get; private set; }
    public DateTimeOffset? ScannedAt { get; private set; }
    public Guid UploadedBy { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public static ClaimDocument Create(Guid claimId, Guid revisionId, string suggestedName, FileKind kind, int size,
        byte[] sha256, Guid uploadedBy, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            ClaimId = claimId,
            RevisionId = revisionId,
            FileName = FileKinds.SafeName(suggestedName, kind),
            ContentType = kind.ContentType,
            Size = size,
            Sha256 = sha256,
            Scan = ScanStatus.Waiting,
            UploadedBy = uploadedBy,
            UploadedAt = now,
        };

    public void Record(ScanStatus result, DateTimeOffset now)
    {
        if (Scan is not ScanStatus.Waiting)
        {
            throw new ClaimConflictException("This file was already scanned.");
        }

        Scan = result;
        ScannedAt = result is ScanStatus.Waiting ? null : now;
    }
}

public sealed record FileKind(string Extension, string ContentType);

/// <summary>Decides what a file is from its first bytes. The name and the type the browser claims are not trusted.</summary>
public static class FileKinds
{
    private static readonly FileKind Pdf = new(".pdf", "application/pdf");
    private static readonly FileKind Png = new(".png", "image/png");
    private static readonly FileKind Jpeg = new(".jpg", "image/jpeg");

    public static FileKind? Recognize(ReadOnlySpan<byte> content) =>
        content.StartsWith("%PDF-"u8) ? Pdf
        : content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? Png
        : content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? Jpeg
        : null;

    /// <summary>Keeps ordinary letters from the name and always uses the extension of the real type.</summary>
    public static string SafeName(string suggested, FileKind kind)
    {
        var name = suggested[(suggested.LastIndexOfAny(['/', '\\']) + 1)..];
        var dot = name.LastIndexOf('.');
        var clean = new string([.. (dot > 0 ? name[..dot] : name)
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ' ' ? c : '_').Take(80)]).Trim(' ', '_');
        return (clean.Length == 0 ? "document" : clean) + kind.Extension;
    }
}

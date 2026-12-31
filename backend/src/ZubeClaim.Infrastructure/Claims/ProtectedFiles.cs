using System.Security.Cryptography;
using ZubeClaim.Application.Claims;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Infrastructure.Claims;

/// <summary>The same protection for every uploaded file: recognized by its first bytes, encrypted, scanned, and compared with its fingerprint.</summary>
public sealed class ProtectedFiles(IDocumentStore store, IVirusScanner scanner)
{
    public static FileKind Recognize(byte[] content) =>
        content.Length is 0 or > ClaimDocument.LargestBytes || FileKinds.Recognize(content) is not { } kind
            ? throw new DomainRuleException("Send a PDF, JPG or PNG file of at most 10 MB.")
            : kind;

    /// <summary>Waiting means that nobody could give a trustworthy answer. The file then stays locked.</summary>
    public async Task<ScanStatus> ScanAsync(Guid id, byte[] sha256, CancellationToken cancellationToken) =>
        await OpenAsync(id, sha256, cancellationToken) is not { } content ? ScanStatus.Waiting
        : await scanner.ScanAsync(content, cancellationToken) switch
        {
            ScanAnswer.Clean => ScanStatus.Clean,
            ScanAnswer.Infected => ScanStatus.Infected,
            _ => ScanStatus.Waiting,
        };

    /// <summary>Null if the file is missing or was altered.</summary>
    public async Task<byte[]?> OpenAsync(Guid id, byte[] sha256, CancellationToken cancellationToken) =>
        await store.ReadAsync(id, cancellationToken) is { } content && SHA256.HashData(content).AsSpan().SequenceEqual(sha256) ? content : null;

    public Task SaveAsync(Guid id, byte[] content, CancellationToken cancellationToken) => store.SaveAsync(id, content, cancellationToken);

    public void Delete(Guid id) => store.Delete(id);
}

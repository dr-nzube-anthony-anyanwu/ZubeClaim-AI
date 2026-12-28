using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Claims;

namespace ZubeClaim.Infrastructure.Claims;

public sealed class DocumentStoreOptions
{
    /// <summary>A private folder outside the repository and outside anything the website serves.</summary>
    public string? Directory { get; set; }
}

public sealed class DocumentStoreValidator : IValidateOptions<DocumentStoreOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentStoreOptions options) =>
        !string.IsNullOrWhiteSpace(options.Directory) && Path.IsPathFullyQualified(options.Directory)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Setting 'Documents:Directory' must be a full path to a private folder.");
}

/// <summary>
/// Each file is encrypted for its own document ID, so files cannot be swapped or altered unnoticed.
/// The name on disk is only that ID; nothing the sender typed is used as a path.
/// </summary>
public sealed class EncryptedDocumentStore(IOptions<DocumentStoreOptions> options, IDataProtectionProvider protection) : IDocumentStore
{
    public async Task SaveAsync(Guid documentId, byte[] content, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Private documents need Linux file permissions.");
        }

        Directory.CreateDirectory(options.Value.Directory!,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        await using var file = new FileStream(PathOf(documentId), new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
        });
        await file.WriteAsync(Protector(documentId).Protect(content), cancellationToken);
    }

    public async Task<byte[]?> ReadAsync(Guid documentId, CancellationToken cancellationToken)
    {
        try
        {
            return Protector(documentId).Unprotect(await File.ReadAllBytesAsync(PathOf(documentId), cancellationToken));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or CryptographicException)
        {
            return null; // missing or altered: treat it as not there
        }
    }

    public void Delete(Guid documentId)
    {
        if (Directory.Exists(options.Value.Directory))
        {
            File.Delete(PathOf(documentId));
        }
    }

    private string PathOf(Guid documentId) => Path.Combine(options.Value.Directory!, documentId.ToString("N"));

    private IDataProtector Protector(Guid documentId) => protection.CreateProtector("ZubeClaim.Documents.v1", documentId.ToString("N"));
}

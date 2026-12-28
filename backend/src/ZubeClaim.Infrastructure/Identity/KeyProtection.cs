using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace ZubeClaim.Infrastructure.Identity;

/// <summary>
/// The keys that protect sign-in cookies live in the database, encrypted with this certificate.
/// The certificate stays outside the database, so a copied database alone cannot forge a sign-in (ADR-017).
/// </summary>
public sealed class KeyProtectionOptions
{
    public const string Section = "KeyProtection";

    public string? CertificatePath { get; set; }
    public string? CertificatePassword { get; set; }

    public static X509Certificate2? TryLoad(IConfiguration configuration)
    {
        var options = configuration.GetSection(Section).Get<KeyProtectionOptions>();
        if (string.IsNullOrWhiteSpace(options?.CertificatePath) || string.IsNullOrWhiteSpace(options.CertificatePassword))
        {
            return null;
        }

        try
        {
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(options.CertificatePath, options.CertificatePassword);
            return certificate.HasPrivateKey ? certificate : null;
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

public sealed class KeyProtectionValidator(IConfiguration configuration) : IValidateOptions<KeyProtectionOptions>
{
    public ValidateOptionsResult Validate(string? name, KeyProtectionOptions options)
    {
        using var certificate = KeyProtectionOptions.TryLoad(configuration);
        return certificate is null
            ? ValidateOptionsResult.Fail(
                "Settings 'KeyProtection:CertificatePath' and 'KeyProtection:CertificatePassword' must name a certificate with a private key.")
            : ValidateOptionsResult.Success;
    }
}

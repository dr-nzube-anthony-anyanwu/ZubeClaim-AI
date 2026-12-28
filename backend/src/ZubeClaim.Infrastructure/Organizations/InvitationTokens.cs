using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace ZubeClaim.Infrastructure.Organizations;

public static class InvitationTokens
{
    /// <summary>256 random bits: impossible to guess. Only the hash is stored.</summary>
    public static (string Token, byte[] Hash) Create()
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    public static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));
}

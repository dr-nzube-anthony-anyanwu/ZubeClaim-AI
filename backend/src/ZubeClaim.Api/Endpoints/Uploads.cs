using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Api.Endpoints;

public static class Uploads
{
    /// <summary>Reads at most one byte more than allowed, whatever size the sender claims. Null means too large.</summary>
    public static async Task<byte[]?> ReadAsync(HttpRequest request, CancellationToken cancel)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancel)) > 0)
        {
            if (buffer.Length + read > ClaimDocument.LargestBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}

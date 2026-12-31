using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Claims;

public sealed class DocumentTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Clean_document_reaches_the_reviewer_as_a_download_and_is_encrypted_on_disk()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.DraftAsync();
        var document = await ClaimDesk.UploadedAsync(desk.Clerk, id, name: "../../eye report.exe");
        Assert.Equal(("eye report.pdf", "Clean"), (document.GetProperty("fileName").GetString(), document.GetProperty("scan").GetString()));
        var path = $"/api/v1/claims/{id}/documents/{document.GetProperty("id").GetGuid()}/content";
        Assert.Equal(HttpStatusCode.NotFound, await desk.Reviewer.StatusAsync(path)); // still a draft
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });

        using var opened = await desk.Reviewer.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal(ClaimDesk.Pdf, await opened.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal("attachment", opened.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", opened.Headers.GetValues("X-Content-Type-Options").Single());

        var file = Assert.Single(Directory.GetFiles(factory.DocumentsDirectory));
        Assert.DoesNotContain("fictional document", Encoding.Latin1.GetString(await File.ReadAllBytesAsync(file, Cancel)), StringComparison.Ordinal);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(file));
        await using var database = World.SetupDatabase();
        var documentId = document.GetProperty("id").GetGuid();
        Assert.Equal(1, await database.AuditEvents.CountAsync(a => a.SubjectId == documentId && a.Action == "document.opened", Cancel));

        // A file changed on disk is refused, not served.
        var bytes = await File.ReadAllBytesAsync(file, Cancel);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(file, bytes, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, await desk.Reviewer.StatusAsync(path));
    }

    [Fact]
    public async Task While_the_scanner_is_off_the_file_stays_locked_for_everyone()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.DraftAsync();
        factory.Scanner.Answer = ScanAnswer.Unavailable;
        var document = await ClaimDesk.UploadedAsync(desk.Clerk, id);
        var documentPath = $"/api/v1/claims/{id}/documents/{document.GetProperty("id").GetGuid()}";
        Assert.Equal("Waiting", document.GetProperty("scan").GetString());
        Assert.Equal(HttpStatusCode.NotFound, await desk.Clerk.StatusAsync(documentPath + "/content"));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 }, HttpStatusCode.UnprocessableEntity);

        factory.Scanner.Answer = ScanAnswer.Clean;
        using var scanned = await desk.Clerk.PostAsync(documentPath + "/scan");
        Assert.Contains("Clean", await scanned.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await desk.Clerk.StatusAsync(documentPath + "/content"));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });
    }

    [Fact]
    public async Task Infected_file_is_destroyed_and_blocks_the_claim_until_removed()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.DraftAsync();
        factory.Scanner.Answer = ScanAnswer.Infected;
        var document = await ClaimDesk.UploadedAsync(desk.Clerk, id);
        var path = $"/api/v1/claims/{id}/documents/{document.GetProperty("id").GetGuid()}";
        Assert.Equal("Infected", document.GetProperty("scan").GetString());
        Assert.Empty(Directory.GetFiles(factory.DocumentsDirectory));
        factory.Scanner.Answer = ScanAnswer.Clean;
        using var again = await desk.Clerk.PostAsync(path + "/scan"); // a second opinion is not possible
        Assert.Contains("Infected", await again.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, await desk.Clerk.StatusAsync(path + "/content"));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 }, HttpStatusCode.UnprocessableEntity);

        using var removed = await desk.Clerk.SendAsync(HttpMethod.Delete, path);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });
    }

    [Fact]
    public async Task Waiting_too_long_behind_someone_else_answers_busy_and_changes_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.DraftAsync();
        await using var database = World.SetupDatabase();
        await using (await database.Database.BeginTransactionAsync(Cancel))
        {
            await database.Database.ExecuteSqlAsync($"SELECT 1 FROM app.claims WHERE id = {id} FOR UPDATE", Cancel);
            using var busy = await ClaimDesk.UploadAsync(desk.Clerk, id, ClaimDesk.Pdf);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
            Assert.Contains("The system is busy", await busy.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        Assert.Empty(Directory.GetFiles(factory.DocumentsDirectory));
        using var later = await ClaimDesk.UploadAsync(desk.Clerk, id, ClaimDesk.Pdf);
        Assert.Equal(HttpStatusCode.Created, later.StatusCode);
    }

    [Fact]
    public async Task Disguised_empty_oversized_and_too_many_files_are_refused()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.DraftAsync();
        foreach (var content in new[] { "MZ this is a program"u8.ToArray(), "<html><script>alert(1)</script>"u8.ToArray(), [] })
        {
            using var refused = await ClaimDesk.UploadAsync(desk.Clerk, id, content, "report.pdf");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        }

        using var large = await ClaimDesk.UploadAsync(desk.Clerk, id, [.. ClaimDesk.Pdf, .. RandomNumberGenerator.GetBytes(10 * 1024 * 1024)]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        // Thirteen at the same moment wait for each other. On a loaded computer some are told "busy, try again", so they do.
        async Task<HttpResponseMessage> PersistentAsync()
        {
            for (var tries = 1; ; tries++)
            {
                var answer = await ClaimDesk.UploadAsync(desk.Clerk, id, ClaimDesk.Pdf);
                if (answer.StatusCode is not HttpStatusCode.ServiceUnavailable || tries == 5)
                {
                    return answer;
                }

                answer.Dispose();
            }
        }

        var uploads = await Task.WhenAll(Enumerable.Range(0, 13).Select(_ => PersistentAsync()));
        Assert.Equal(10, uploads.Count(u => u.StatusCode is HttpStatusCode.Created)); // sent together, still at most ten
        Assert.Equal(10, Directory.GetFiles(factory.DocumentsDirectory).Length); // refused uploads leave no file behind
        foreach (var upload in uploads)
        {
            upload.Dispose();
        }
    }

    [Fact]
    public async Task Other_clinics_insurers_and_roles_cannot_open_or_change_a_document()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        var (auditorClient, _, _) = await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.Auditor);
        using var auditor = auditorClient;
        var id = await desk.DraftAsync();
        var document = (await ClaimDesk.UploadedAsync(desk.Clerk, id)).GetProperty("id").GetGuid();
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });
        var path = $"/api/v1/claims/{id}/documents/{document}/content";

        foreach (var client in new[] { other.Clerk, other.Reviewer, auditor, desk.Insurer.Admin })
        {
            Assert.Equal(HttpStatusCode.NotFound, await client.StatusAsync(path));
        }

        // Reaching the document through a claim the attacker does own.
        var own = await other.DraftAsync();
        Assert.Equal(HttpStatusCode.NotFound, await other.Clerk.StatusAsync($"/api/v1/claims/{own}/documents/{document}/content"));
        using var upload = await ClaimDesk.UploadAsync(other.Clerk, id, ClaimDesk.Pdf);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        using var late = await ClaimDesk.UploadAsync(desk.Clerk, id, ClaimDesk.Pdf);
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        using var removal = await desk.Clerk.SendAsync(HttpMethod.Delete, $"/api/v1/claims/{id}/documents/{document}");
        Assert.Equal(HttpStatusCode.Conflict, removal.StatusCode);
    }
}

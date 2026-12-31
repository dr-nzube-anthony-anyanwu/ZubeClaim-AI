using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>A child who is the insured person of a desk, and an adult member of the same insurer.</summary>
public static class Family
{
    public const string Links = "/api/v1/guardian-links";
    public static readonly DateOnly ChildBorn = Insurer.Today.AddYears(-9);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<Guid> MemberAsync(Insurer insurer, DateOnly? born = null) => insurer.AddAsync("/api/v1/insured-members",
        new { memberNumber = $"SYN-{Guid.NewGuid():N}"[..20], displayName = "Fictional Relative", dateOfBirth = born ?? new DateOnly(1984, 2, 3) });

    /// <summary>An adult member with an account and two-step sign-in, not linked to anybody.</summary>
    public static async Task<(Guid Member, SecureClient Client)> AdultAsync(ApiFactory factory, Insurer insurer)
    {
        var member = await MemberAsync(insurer);
        return (member, await MemberDesk.JoinAsync(factory, insurer, member));
    }

    public static async Task<(HttpStatusCode Status, Guid Id, string Text)> TryLinkAsync(SecureClient admin, Guid child, Guid guardian, string relation = "Parent", string proof = "BirthCertificate")
    {
        using var response = await admin.PostAsync(Links, new { childId = child, guardianId = guardian, relation, proof });
        var text = await response.Content.ReadAsStringAsync(Cancel);
        return (response.StatusCode, response.StatusCode is HttpStatusCode.Created ? JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid() : Guid.Empty, text);
    }

    public static async Task<Guid> LinkAsync(Insurer insurer, Guid guardian)
    {
        var (status, id, text) = await TryLinkAsync(insurer.Admin, insurer.MemberId, guardian);
        Assert.True(status is HttpStatusCode.Created, text);
        return id;
    }

    public static async Task<(SecureClient Parent, Guid Link, Guid Member)> ParentAsync(ApiFactory factory, Insurer insurer)
    {
        var (member, client) = await AdultAsync(factory, insurer);
        return (client, await LinkAsync(insurer, member), member);
    }

    /// <summary>Somebody who works at the insurer, is insured there, and is the child's verified parent.</summary>
    public static async Task<(SecureClient Client, Guid Link)> StaffParentAsync(ApiFactory factory, Insurer insurer, StaffRole role)
    {
        var (client, person, _) = await new World(factory).StaffAsync(insurer.Organization, role);
        var member = await MemberAsync(insurer);
        Assert.Equal(HttpStatusCode.OK, await MemberDesk.AcceptAsync(client, await MemberDesk.InviteAsync(factory, insurer.Admin, member, person.Email)));
        return (client, await LinkAsync(insurer, member));
    }

    public static string Of(Guid child, string page) => $"/api/v1/my/children/{child}/{page}";

    /// <summary>Every page about the child, and the list of children, are closed.</summary>
    public static async Task ExpectNothingAsync(SecureClient client, Guid child, Guid claim)
    {
        Assert.Equal(0, (await client.JsonAsync("/api/v1/my/children")).GetArrayLength());
        foreach (var page in new[] { "coverage", "claims", $"claims/{claim}", "authorizations", "cover-checks" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await client.StatusAsync(Of(child, page)));
        }

        using var appeal = await client.PostAsync(Of(child, $"claims/{claim}/appeal"), new { version = 4, message = "Please look at this again." });
        Assert.Equal(HttpStatusCode.NotFound, appeal.StatusCode);
    }
}

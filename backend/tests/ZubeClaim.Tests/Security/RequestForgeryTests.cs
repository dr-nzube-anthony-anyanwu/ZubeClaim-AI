using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Security;

public sealed class RequestForgeryTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_change_without_a_valid_token_is_refused_even_when_signed_in()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var (client, _, _) = await world.StaffAsync(clinic, StaffRole.ProviderAdmin);
        using var owner = client;
        using var stranger = new SecureClient(factory);
        var strangersToken = (await stranger.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();

        foreach (var token in new[] { null, "made-up", strangersToken })
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/organizations/{clinic.Id}")
            {
                Content = JsonContent.Create(new { displayName = "Taken over" }),
            };
            if (token is not null)
            {
                request.Headers.Add("X-CSRF-TOKEN", token);
            }

            using var response = await owner.Http.SendAsync(request, Cancel);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Equal(clinic.DisplayName,
            (await owner.JsonAsync($"/api/v1/organizations/{clinic.Id}")).GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Sign_in_needs_a_token_and_https()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var https = new SecureClient(factory);
        using var http = factory.CreateClient();

        using var noToken = await https.Http.PostAsJsonAsync("/api/v1/auth/sign-in", new { email = "a@b.example", password = "x" }, Cancel);
        using var plain = await http.GetAsync("/api/v1/auth/csrf", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, plain.StatusCode);
        Assert.False(plain.Headers.Contains("Set-Cookie"));
    }
}

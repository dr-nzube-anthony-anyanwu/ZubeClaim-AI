using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>A fictional insurer with a published plan, one contracted clinic and one enrolled member, built through the API.</summary>
public sealed class Insurer : IDisposable
{
    public static readonly DateOnly Today = BusinessCalendar.Today(DateTimeOffset.UtcNow);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public required Organization Organization { get; init; }
    public required SecureClient Admin { get; init; }
    public required Organization Clinic { get; init; }
    public required SecureClient Clerk { get; init; }
    public Guid PlanId { get; private set; }
    public Guid VersionId { get; private set; }
    public Guid ContractId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid EnrollmentId { get; private set; }
    public string MemberNumber { get; } = $"SYN-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";
    public DateOnly BirthDate { get; private init; } = new(1985, 5, 17);
    public DateOnly EnrolledFrom { get; } = Today.AddDays(-100);
    public DateOnly EnrolledTo { get; } = Today.AddDays(60);

    public static async Task<Insurer> CreateAsync(ApiFactory factory, Func<Insurer, Task>? addToPlan = null, DateOnly? born = null)
    {
        var world = new World(factory);
        var organization = await World.OrganizationAsync(OrganizationType.Insurer);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        var insurer = new Insurer
        {
            Organization = organization,
            Admin = (await world.StaffAsync(organization, StaffRole.InsurerAdmin)).Client,
            Clinic = clinic,
            BirthDate = born ?? new DateOnly(1985, 5, 17),
            Clerk = (await world.StaffAsync(clinic, StaffRole.ProviderClerk)).Client,
        };
        insurer.PlanId = await insurer.AddAsync("/api/v1/plans", new { name = "ZC-Fictional Gold" });
        insurer.VersionId = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions",
            new { startsOn = Today.AddDays(-200), endsOn = Today.AddDays(150), annualLimit = "500000.00" });
        await insurer.AddServiceAsync(insurer.VersionId, "CONSULT", "15000.00", 10, 0, true);
        await insurer.AddServiceAsync(insurer.VersionId, "SURGERY", "250000.00", 20, 120, true);
        await insurer.AddServiceAsync(insurer.VersionId, "COSMETIC", "90000.00", 0, 0, false);
        await (addToPlan?.Invoke(insurer) ?? Task.CompletedTask);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{insurer.VersionId}/publish", new { }, HttpStatusCode.NoContent);
        insurer.ContractId = await insurer.AddAsync("/api/v1/contracts", new { providerId = clinic.Id, startsOn = Today.AddDays(-150) });
        insurer.MemberId = await insurer.AddAsync("/api/v1/insured-members",
            new { memberNumber = insurer.MemberNumber, displayName = "Fictional Member", dateOfBirth = insurer.BirthDate });
        insurer.EnrollmentId = await insurer.AddAsync("/api/v1/enrollments",
            new { memberId = insurer.MemberId, planVersionId = insurer.VersionId, startsOn = insurer.EnrolledFrom, endsOn = insurer.EnrolledTo });
        return insurer;
    }

    public Task<Guid> AddServiceAsync(Guid version, string code, string price, int percent, int wait, bool covered) =>
        AddAsync($"/api/v1/plan-versions/{version}/services",
            new { code, description = "Fictional service", isCovered = covered, price, memberPercent = percent, waitingDays = wait });

    public async Task<Guid> AddAsync(string path, object body)
    {
        using var response = await Admin.PostAsync(path, body);
        Assert.True(response.StatusCode is HttpStatusCode.Created, $"{path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)}");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    public async Task ExpectAsync(HttpMethod method, string path, object body, HttpStatusCode expected)
    {
        using var response = await Admin.SendAsync(method, path, body);
        Assert.Equal(expected, response.StatusCode);
    }

    public Task<HttpResponseMessage> AskAsync(SecureClient client, DateOnly? date = null, string service = "CONSULT",
        string? number = null, DateOnly? born = null) => client.PostAsync("/api/v1/eligibility/checks", new
        {
            insurerId = Organization.Id,
            memberNumber = number ?? MemberNumber,
            dateOfBirth = born ?? BirthDate,
            serviceDate = date ?? Today,
            serviceCode = service,
        });

    public async Task<JsonElement> AnswerAsync(DateOnly? date = null, string service = "CONSULT", string? number = null, DateOnly? born = null)
    {
        using var response = await AskAsync(Clerk, date, service, number, born);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    public void Dispose()
    {
        Admin.Dispose();
        Clerk.Dispose();
    }
}

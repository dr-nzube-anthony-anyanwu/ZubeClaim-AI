using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Identity;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Tests.Support;

public sealed record Person(Guid UserId, string Email, string Password, string? Secret);

/// <summary>Creates fictional organizations and people with fresh IDs, so tests never depend on each other.</summary>
public sealed class World(ApiFactory factory)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    public static async Task<Organization> OrganizationAsync(OrganizationType type)
    {
        var organization = Organization.Create(type, $"ZC-Fictional {type} {Guid.NewGuid():N}", Now);
        await SaveAsync(organization);
        return organization;
    }

    public static async Task<InsuredMember> InsuredMemberAsync(Organization insurer, Guid? userId = null)
    {
        var member = InsuredMember.Create(insurer.Id, $"SYN-{Guid.NewGuid().ToString("N")[..20]}", "Fictional Member", new DateOnly(1990, 1, 1), userId, Now);
        await SaveAsync(member);
        return member;
    }

    public async Task<Person> PersonAsync(bool twoSteps = false)
    {
        var email = $"{Guid.NewGuid():N}@people.example";
        var password = $"fictional pass {Guid.NewGuid():N}";
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Fictional Person" };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        string? secret = null;
        if (twoSteps)
        {
            await users.ResetAuthenticatorKeyAsync(user);
            secret = await users.GetAuthenticatorKeyAsync(user);
            await users.SetTwoFactorEnabledAsync(user, true);
        }

        return new Person(user.Id, email, password, secret);
    }

    public static async Task<StaffMembership> JoinAsync(Person person, Organization organization, StaffRole role, ClinicDuties? duties = null)
    {
        var membership = StaffMembership.Create(person.UserId, organization.Id, organization.Type, role, Now, duties ?? (role.BelongsTo(OrganizationType.Provider) ? ClinicDuties.All : ClinicDuties.None));
        await SaveAsync(membership);
        return membership;
    }

    /// <summary>A signed-in member of staff, through the real sign-in address.</summary>
    [SuppressMessage("Reliability", "CA2000", Justification = "The caller owns and disposes the client.")]
    public async Task<(SecureClient Client, Person Person, StaffMembership Membership)> StaffAsync(
        Organization organization, StaffRole role, ClinicDuties? duties = null)
    {
        // Most tests are about something else, so clinic staff have every duty unless a test says otherwise.
        var person = await PersonAsync(role.RequiresTwoStepSignIn(duties ?? (role.BelongsTo(OrganizationType.Provider) ? ClinicDuties.All : ClinicDuties.None)));
        var membership = await JoinAsync(person, organization, role, duties);
        return (await SignedInAsync(person), person, membership);
    }

    public async Task<SecureClient> SignedInAsync(Person person)
    {
        var client = new SecureClient(factory);
        using var response = await client.SignInAsync(
            person.Email, person.Password, person.Secret is null ? null : Code(person.Secret));
        Assert.Contains("\"done\"", await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        return client;
    }

    public async Task<string> LastInvitationTokenAsync(char after = '#')
    {
        var text = await File.ReadAllTextAsync(factory.NewestLetter(), Cancel);
        return text[(text.IndexOf(after, StringComparison.Ordinal) + 1)..].Split('\n')[0].Trim();
    }

    public static ZubeClaimDbContext SetupDatabase() => new(MigrationOptions.Create(TestSettings.MigrationDatabase));

    /// <summary>The same calculation an authenticator app does (RFC 6238).</summary>
    [SuppressMessage("Security", "CA5350", Justification = "SHA-1 is what the TOTP standard and authenticator apps use.")]
    public static string Code(string secret, int stepOffset = 0)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(secret.TrimEnd('=').Select(c => Convert.ToString(alphabet.IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
        var key = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
        var step = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(step, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30) + stepOffset);
        var hash = HMACSHA1.HashData(key, step);
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 15)) & int.MaxValue;
        return (number % 1_000_000).ToString("000000", CultureInfo.InvariantCulture);
    }

    private static async Task SaveAsync(object entity)
    {
        await using var database = SetupDatabase();
        database.Add(entity);
        await database.SaveChangesAsync(Cancel);
    }
}

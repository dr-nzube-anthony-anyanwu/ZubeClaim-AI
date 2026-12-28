using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Infrastructure.Persistence;

// Local setup only. It uses the migration account, which the API never has.
const string Setting = "ZUBECLAIM_MIGRATIONS_CONNECTION";
var connection = Environment.GetEnvironmentVariable(Setting);
if (args is not [var command, ..] || string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine($"Usage: set {Setting}, then run: migrate | seed-demo OUTBOX_FOLDER");
    return 2;
}

var target = new NpgsqlConnectionStringBuilder(connection);
if (target.Host is not "127.0.0.1" || target.Database is not ("zubeclaim" or "zubeclaim_test"))
{
    Console.Error.WriteLine("Refused: this tool works only with the local ZubeClaim databases.");
    return 2;
}

await using var database = new ZubeClaimDbContext(MigrationOptions.Create(connection));
switch (command)
{
    case "migrate":
        await database.Database.MigrateAsync();
        Console.WriteLine($"Database '{target.Database}' is up to date.");
        return 0;
    case "seed-demo" when args.Length == 2 && target.Database is "zubeclaim":
        await SeedAsync(args[1]);
        return 0;
    default:
        Console.Error.WriteLine("Unknown command.");
        return 2;
}

// Fictional data only. No passwords are created: the first administrators choose their own through an invitation.
async Task SeedAsync(string outbox)
{
    (OrganizationType Type, string Name, string Admin)[] demo =
    [
        (OrganizationType.Platform, "ZC-Fictional Platform", "operator@platform.example"),
        (OrganizationType.Provider, "ZC-Fictional Eye Clinic", "admin@eye-clinic.example"),
        (OrganizationType.Provider, "ZC-Fictional General Hospital", "admin@general-hospital.example"),
        (OrganizationType.Insurer, "ZC-Fictional Health Plan", "admin@health-plan.example"),
        (OrganizationType.Insurer, "ZC-Fictional Care HMO", "admin@care-hmo.example"),
    ];
    var delivery = new FileInvitationDelivery(Options.Create(new InvitationOptions { OutboxDirectory = outbox }));
    var now = DateTimeOffset.UtcNow;
    var next = 1;

    foreach (var (type, name, admin) in demo)
    {
        var organization = await database.Organizations.SingleOrDefaultAsync(o => o.DisplayName == name);
        if (organization is null)
        {
            organization = Organization.Create(type, name, now);
            database.Organizations.Add(organization);
            for (var i = 0; type is OrganizationType.Insurer && i < 3; i++, next++)
            {
                database.InsuredMembers.Add(InsuredMember.Create(
                    organization.Id, $"SYN-MEM-{next:0000}", $"Fictional Member {next}", new DateOnly(1990, 1, next), null, now));
            }
        }

        if (!await database.StaffMemberships.AnyAsync(m => m.OrganizationId == organization.Id))
        {
            var (token, hash) = InvitationTokens.Create();
            var invitation = Invitation.Create(
                organization, admin.ToUpperInvariant(), RoleRules.FirstAdministrator(type), hash, null, now);
            database.Invitations.Add(invitation);
            await database.SaveChangesAsync();
            await delivery.DeliverAsync(invitation.Id, admin, name, token, CancellationToken.None);
            Console.WriteLine($"Invitation written for {admin}");
        }
    }

    await database.SaveChangesAsync();
}

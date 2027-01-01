using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using ZubeClaim.DevTools;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Infrastructure.Persistence;

// Local setup only. It uses the migration account, which the API never has.
const string Setting = "ZUBECLAIM_MIGRATIONS_CONNECTION";
var connection = Environment.GetEnvironmentVariable(Setting);
if (args is not [var command, ..] || string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine($"Usage: set {Setting}, then run: migrate | seed-demo OUTBOX_FOLDER | seed-operator OUTBOX_FOLDER | pass-time REQUEST MINUTES | ai-limits [CALLS USD_PER_DAY USD_IN_TOTAL] | ai-show SETTINGS | ai-measure SETTINGS COUNT OUTPUT [KEY_FILE]");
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
    case "ai-limits" when args.Length == 1:
        await AssistantTools.ShowLimitsAsync(database);
        return 0;
    case "ai-limits" when args.Length == 4:
        return await AssistantTools.SetLimitsAsync(database, args[1], args[2], args[3]) ? 0 : 2;
    case "ai-show" when args.Length == 2:
        AssistantTools.ShowRequests(AssistantTools.ReadOptions(args[1], null));
        return 0;
    case "ai-measure" when args.Length is 4 or 5: // settings file, number of claims, output file, and only for a live run the key file
        await AssistantTools.MeasureAsync(database, AssistantTools.ReadOptions(args[1], args.ElementAtOrDefault(4)),
            int.Parse(args[2].Split('+')[0], System.Globalization.CultureInfo.InvariantCulture), args[3],
            args[2].Contains('+', StringComparison.Ordinal) ? int.Parse(args[2].Split('+')[1], System.Globalization.CultureInfo.InvariantCulture) : 0); // "10+25" means ten claims, after the first 25
        return 0;
    case "seed-operator" when args.Length == 2 && target.Database is "zubeclaim_test":
        await SeedOperatorAsync(args[1]);
        return 0;
    // For browser tests only: nobody can wait an hour. The whole history of one request moves into the past.
    case "pass-time" when args.Length == 3 && target.Database is "zubeclaim_test" && Guid.TryParse(args[1], out var request)
        && int.TryParse(args[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var minutes):
        return await database.Database.ExecuteSqlAsync($"UPDATE app.authorization_events SET at = at - make_interval(mins => {minutes}) WHERE authorization_id = {request}") > 0 ? 0 : 2;
    default:
        Console.Error.WriteLine("Unknown command.");
        return 2;
}

// The browser tests start from one invited platform operator and create everything else through the website and the API.
async Task SeedOperatorAsync(string outbox)
{
    var now = DateTimeOffset.UtcNow;
    var platform = Organization.Create(OrganizationType.Platform, $"ZC-Fictional Platform {now:yyyyMMddHHmmss}", now);
    var (token, hash) = InvitationTokens.Create();
    var email = $"operator-{Guid.NewGuid():N}@people.example";
    var invitation = Invitation.Create(platform, email.ToUpperInvariant(), StaffRole.PlatformOperator, hash, null, now);
    database.AddRange(platform, invitation);
    await database.SaveChangesAsync();
    // Checks left over from other tests would keep the background worker busy.
    await database.Database.ExecuteSqlAsync($"UPDATE app.claim_checks SET state = 'Done', finished_at = now() WHERE state = 'Waiting'");
    await new FileInvitationDelivery(Options.Create(new InvitationOptions { OutboxDirectory = outbox }))
        .DeliverAsync(invitation.Id, email, platform.DisplayName, token, CancellationToken.None);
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
    await SeedCoverageAsync(now);
    await SeedEyeCareAsync(now);
    await SeedAuthorizationAsync(now);
    await SeedVisitorAsync(now);
    await SeedFamilyAsync(now);
    await DemoOutside.SeedAsync(database, now);
    await DemoGlasses.SeedAsync(database, now);
    await DemoWaiting.SeedAsync(database, now);
    await DemoPrices.SeedAsync(database, now);
    await DemoMoney.SeedAsync(database, now);
    await DemoOutsideMoney.SeedAsync(database, now);

    // Two of each: an appeal needs a different reviewer, and a payment needs two officers.
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    await InviteAsync(insurer, StaffRole.ClaimsReviewer, outbox, now, "reviewer-one@health-plan.example", "reviewer-two@health-plan.example");
    // Two more people at the clinic, to see what the front desk and billing see.
    var eyeClinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
    await InviteAsync(eyeClinic, StaffRole.ProviderClerk, outbox, now, "reception@eye-clinic.example");
    await InviteWithAsync(eyeClinic, StaffRole.ProviderClerk, ClinicDuties.Billing, outbox, now, "billing@eye-clinic.example");
    await InviteAsync(insurer, StaffRole.SettlementOfficer, outbox, now, "officer-one@health-plan.example", "officer-two@health-plan.example");

    // A separate insurer with claims that show hints.
    var demoMutual = await DemoClaims.SeedAsync(database, now);
    await InviteAsync(demoMutual, StaffRole.ClaimsReviewer, outbox, now, "reviewer@demo-mutual.example");
    await InviteAsync(demoMutual, StaffRole.Auditor, outbox, now, "auditor@demo-mutual.example");

    // The enrolled member can sign in too, and sees only their own cover and claims.
    const string memberEmail = "member@people.example";
    var enrolled = await database.InsuredMembers.OrderBy(m => m.MemberNumber)
        .FirstAsync(m => m.MemberNumber.StartsWith("SYN-MEM-") && database.Enrollments.Any(e => e.MemberId == m.Id) && database.Organizations.Any(o => o.Id == m.InsurerId && o.DisplayName == "ZC-Fictional Health Plan"));
    if (enrolled.UserId is null)
    {
        var (token, hash) = InvitationTokens.Create();
        var invitation = MemberInvitation.Create(enrolled, memberEmail.ToUpperInvariant(), hash, Guid.Empty, now);
        database.MemberInvitations.Add(invitation);
        await database.SaveChangesAsync();
        await delivery.DeliverAsync(invitation.Id, memberEmail, "ZubeClaim AI as an insured member", token, CancellationToken.None);
        Console.WriteLine($"Invitation written for {memberEmail}, member {enrolled.MemberNumber}");
    }
}

Task InviteAsync(Organization insurer, StaffRole role, string outbox, DateTimeOffset now, params string[] emails) => InviteWithAsync(insurer, role, null, outbox, now, emails);

async Task InviteWithAsync(Organization insurer, StaffRole role, ClinicDuties? duties, string outbox, DateTimeOffset now, params string[] emails)
{
    var delivery = new FileInvitationDelivery(Options.Create(new InvitationOptions { OutboxDirectory = outbox }));
    foreach (var email in emails)
    {
        var address = email.ToUpperInvariant();
        if (await database.Users.AnyAsync(u => u.NormalizedEmail == address))
        {
            continue; // this person already has an account
        }

        var (token, hash) = InvitationTokens.Create();
        var invitation = Invitation.Create(insurer, address, role, hash, null, now, duties);
        database.Invitations.Add(invitation);
        await database.SaveChangesAsync();
        await delivery.DeliverAsync(invitation.Id, email, insurer.DisplayName, token, CancellationToken.None);
        Console.WriteLine($"Invitation written for {email}");
    }
}

// One published plan, one contract and one enrolled member, so coverage can be tried straight away.
async Task SeedCoverageAsync(DateTimeOffset now)
{
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    if (await database.Plans.AnyAsync(p => p.InsurerId == insurer.Id))
    {
        return;
    }

    var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
    var member = await database.InsuredMembers.OrderBy(m => m.MemberNumber).FirstAsync(m => m.InsurerId == insurer.Id);
    var today = BusinessCalendar.Today(now);
    var plan = InsurancePlan.Create(insurer.Id, "ZC-Fictional Silver", now);
    var version = PlanVersion.Draft(plan, 1, today.AddDays(-180), today.AddDays(365), 500_000m, now);
    database.AddRange(plan, version);
    await database.SaveChangesAsync();
    database.AddRange(
        PlanService.Create(version, "CONSULT", "Eye consultation", true, 15_000m, 10m, 0, now),
        PlanService.Create(version, "CATARACT", "Cataract surgery", true, 350_000m, 20m, 270, now),
        PlanService.Create(version, "COSMETIC", "Cosmetic lenses", false, 60_000m, 0m, 0, now));
    await database.SaveChangesAsync();
    version.Publish(3, now);
    await database.SaveChangesAsync();
    database.AddRange(
        ProviderContract.Create(insurer.Id, clinic.Id, today.AddDays(-180), null, now),
        Enrollment.Create(insurer.Id, member.Id, version, today.AddDays(-90), today.AddDays(270), now));
    await database.SaveChangesAsync();
    Console.WriteLine($"Try coverage with member {member.MemberNumber}, born {member.DateOfBirth:yyyy-MM-dd}, service CONSULT.");
}

// A second fictional plan that shows eye care benefits and their limits. The values are made up and belong to no real HMO.
async Task SeedEyeCareAsync(DateTimeOffset now)
{
    const string name = "ZC-Fictional Eye Care Plus";
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    if (await database.Plans.AnyAsync(p => p.InsurerId == insurer.Id && p.Name == name))
    {
        return;
    }

    var today = BusinessCalendar.Today(now);
    var plan = InsurancePlan.Create(insurer.Id, name, now);
    var version = PlanVersion.Draft(plan, 1, today.AddDays(-180), today.AddDays(365), 400_000m, now);
    var tests = PlanBenefit.Create(version, "EYE-TESTS", "Eye tests", null, 2, 12, null, now);
    var frames = PlanBenefit.Create(version, "FRAMES", "Frames", 50_000m, 1, 24, "No designer frames and no sunglasses", now);
    var lenses = PlanBenefit.Create(version, "LENSES", "Spectacle lenses", 60_000m, 2, 24, "Tints and coatings only when listed", now);
    var medicine = PlanBenefit.Create(version, "MEDICINE", "Eye medication", 40_000m, null, null, null, now);
    var scans = PlanBenefit.Create(version, "SCANS", "Investigations", 80_000m, null, null, null, now);
    database.Add(plan);
    database.Add(version);
    await database.SaveChangesAsync();
    database.AddRange(tests, frames, lenses, medicine, scans);
    await database.SaveChangesAsync();
    PlanService Service(string code, string text, decimal price, decimal percent, ServiceCategory category, PlanBenefit? benefit, decimal? fixedShare = null, bool covered = true) =>
        PlanService.Create(version, code, text, covered, price, percent, 0, now, fixedShare, category, benefit);
    database.AddRange(
        Service("CONSULT", "Eye consultation", 15_000m, 0m, ServiceCategory.Consultation, null, 2_000m),
        Service("REFRACT", "Eye test for glasses", 9_000m, 0m, ServiceCategory.Refraction, tests),
        Service("FRAME", "Spectacle frame", 50_000m, 10m, ServiceCategory.Frames, frames),
        Service("LENS-SV", "Single vision lens", 12_000m, 10m, ServiceCategory.Lenses, lenses),
        Service("LENS-BIF", "Bifocal lens", 20_000m, 10m, ServiceCategory.Lenses, lenses),
        Service("LENS-PROG", "Progressive lens", 40_000m, 20m, ServiceCategory.Lenses, lenses),
        Service("DROPS", "Eye drops, one bottle", 8_000m, 10m, ServiceCategory.Medication, medicine),
        Service("OCT", "OCT scan", 35_000m, 10m, ServiceCategory.Investigation, scans),
        Service("FIELDS", "Visual field test", 25_000m, 10m, ServiceCategory.Investigation, scans),
        Service("FUNDUS", "Fundus photograph", 15_000m, 10m, ServiceCategory.Investigation, scans),
        Service("CONTACTS", "Contact lenses", 30_000m, 0m, ServiceCategory.ContactLenses, null, covered: false));
    await database.SaveChangesAsync();
    version.Publish(11, now);
    await database.SaveChangesAsync();

    // The first of the insurer's members without any plan, so nobody's existing cover changes.
    var free = await database.InsuredMembers.OrderBy(m => m.MemberNumber)
        .FirstOrDefaultAsync(m => m.InsurerId == insurer.Id && !database.Enrollments.Any(e => e.MemberId == m.Id));
    if (free is not null)
    {
        database.Add(Enrollment.Create(insurer.Id, free.Id, version, today.AddDays(-90), today.AddDays(270), now));
        await database.SaveChangesAsync();
        Console.WriteLine($"Try eye care benefits with member {free.MemberNumber}, born {free.DateOfBirth:yyyy-MM-dd}, service FRAME.");
    }
}

// A patient of the third plan who has not been treated yet, to try one visit from check to claim.
async Task SeedVisitorAsync(DateTimeOffset now)
{
    const string number = "SYN-VISIT-0001";
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    var version = await database.PlanVersions.Where(v => v.Status == PlanVersionStatus.Published && database.Plans.Any(p => p.Id == v.PlanId && p.InsurerId == insurer.Id && p.Name == "ZC-Fictional Eye Care Complete"))
        .OrderByDescending(v => v.Number).FirstOrDefaultAsync();
    if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == number))
    {
        return;
    }

    if (version is null)
    {
        Console.WriteLine("The visit example was left out, because the plan Eye Care Complete is missing.");
        return;
    }

    var member = InsuredMember.Create(insurer.Id, number, "Fictional Visitor", new DateOnly(1991, 6, 4), null, now);
    database.Add(member);
    await database.SaveChangesAsync();
    var from = BusinessCalendar.Today(now).AddDays(-90);
    database.Add(Enrollment.Create(insurer.Id, member.Id, version, from > version.StartsOn ? from : version.StartsOn, version.EndsOn, now));
    await database.SaveChangesAsync();
    Console.WriteLine($"Try a visit with member {number}, born {member.DateOfBirth:yyyy-MM-dd}.");
}

// A child and a partner of the first member, to try access for a parent. The insurer's administrator makes the link on the website.
async Task SeedFamilyAsync(DateTimeOffset now)
{
    const string number = "SYN-CHILD-0001";
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == number))
    {
        return;
    }

    var version = await database.PlanVersions.Where(v => v.Status == PlanVersionStatus.Published && database.Plans.Any(p => p.Id == v.PlanId && p.InsurerId == insurer.Id && p.Name == "ZC-Fictional Eye Care Complete"))
        .OrderByDescending(v => v.Number).FirstOrDefaultAsync();
    if (version is null)
    {
        Console.WriteLine("The family example was left out, because the plan Eye Care Complete is missing.");
        return;
    }

    var child = InsuredMember.Create(insurer.Id, number, "Fictional Child", new DateOnly(2017, 4, 12), null, now);
    database.Add(child);
    if (!await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == "SYN-PARTNER-0001"))
    {
        database.Add(InsuredMember.Create(insurer.Id, "SYN-PARTNER-0001", "Fictional Partner", new DateOnly(1989, 11, 23), null, now));
    }

    await database.SaveChangesAsync();
    var from = BusinessCalendar.Today(now).AddDays(-90);
    database.Add(Enrollment.Create(insurer.Id, child.Id, version, from > version.StartsOn ? from : version.StartsOn, version.EndsOn, now));
    await database.SaveChangesAsync();
    Console.WriteLine($"Try access for a parent with child {number}, born {child.DateOfBirth:yyyy-MM-dd}.");
}

// A third fictional plan, where some services need the insurer's agreement before treatment. It has a member of its own.
async Task SeedAuthorizationAsync(DateTimeOffset now)
{
    const string name = "ZC-Fictional Eye Care Complete";
    const string number = "SYN-EYE-0001";
    var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
    if (await database.Plans.AnyAsync(p => p.InsurerId == insurer.Id && p.Name == name))
    {
        return;
    }

    if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == number))
    {
        Console.WriteLine($"The authorization example was left out, because member {number} already exists.");
        return;
    }

    var today = BusinessCalendar.Today(now);
    var plan = InsurancePlan.Create(insurer.Id, name, now);
    var version = PlanVersion.Draft(plan, 1, today.AddDays(-180), today.AddDays(365), 600_000m, now);
    var lenses = PlanBenefit.Create(version, "LENSES", "Spectacle lenses", null, 2, 24, "Tints and coatings only when listed", now);
    var member = InsuredMember.Create(insurer.Id, number, "Fictional Eye Patient", new DateOnly(1979, 3, 15), null, now);
    database.AddRange(plan, version, member);
    await database.SaveChangesAsync();
    database.Add(lenses);
    await database.SaveChangesAsync();
    database.AddRange(
        PlanService.Create(version, "CONSULT", "Eye consultation", true, 15_000m, 10m, 0, now, null, ServiceCategory.Consultation),
        PlanService.Create(version, "LENS-SV", "Single vision lens", true, 12_000m, 10m, 0, now, null, ServiceCategory.Lenses, lenses),
        PlanService.Create(version, "LENS-PROG", "Progressive lens", true, 40_000m, 20m, 0, now, null, ServiceCategory.Lenses, lenses, needsAuthorization: true),
        PlanService.Create(version, "OCT", "OCT scan", true, 35_000m, 10m, 0, now, null, ServiceCategory.Investigation, needsAuthorization: true),
        PlanService.Create(version, "LASER", "Laser treatment, one eye", true, 320_000m, 10m, 0, now, null, ServiceCategory.Procedure, needsAuthorization: true));
    await database.SaveChangesAsync();
    version.Publish(5, now);
    database.Add(Enrollment.Create(insurer.Id, member.Id, version, today.AddDays(-90), today.AddDays(270), now));
    await database.SaveChangesAsync();
    Console.WriteLine($"Try asking for authorization with member {number}, born {member.DateOfBirth:yyyy-MM-dd}, service LENS-PROG.");
}

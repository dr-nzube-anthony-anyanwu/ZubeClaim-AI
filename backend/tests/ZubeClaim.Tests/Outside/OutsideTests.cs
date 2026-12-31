using System.Net;
using System.Text.Json;
using ZubeClaim.Application.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using D = ZubeClaim.Tests.Support.OutsideDesk;

namespace ZubeClaim.Tests.Outside;

/// <summary>What a clinic writes down about insurers outside ZubeClaim (ADR-039, TR-87 to TR-89 and TR-106).</summary>
public sealed class OutsideTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Telephone_answer_is_recorded_checked_by_a_colleague_doubted_and_ended_with_a_full_history()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var id = await desk.RecordedAsync();
        var first = await D.ReadAsync(desk.Clerk, id);
        var summary = first.GetProperty("summary");
        Assert.Equal(("Recorded", "AO", "40000.00", "Yes", false, false), (summary.GetProperty("state").GetString(), summary.GetProperty("initials").GetString(), summary.GetProperty("amount").GetString(),
            summary.GetProperty("answer").GetString(), summary.GetProperty("hasDocument").GetBoolean(), summary.GetProperty("iCanCheck").GetBoolean()));
        Assert.True((await D.ReadAsync(desk.Colleague, id)).GetProperty("summary").GetProperty("iCanCheck").GetBoolean());
        Assert.Equal((0, 1), (AuthorizationDesk.Count(await desk.Clerk.JsonAsync("/api/v1/dashboard"), "OutsideToCheck"), AuthorizationDesk.Count(await desk.Colleague.JsonAsync("/api/v1/dashboard"), "OutsideToCheck")));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.CheckAsync(desk.Clerk, id, "LookedInPortal")); // my own record
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.CheckAsync(desk.Colleague, id, "ComparedDocument")); // there is none
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.CheckAsync(desk.Colleague, id, "CalledBack")); // with whom?
        Assert.Equal(HttpStatusCode.NoContent, await D.CheckAsync(desk.Colleague, id, "CalledBack", "Second Agent", DateTimeOffset.UtcNow));
        Assert.Equal(HttpStatusCode.Conflict, await D.CheckAsync(desk.Admin, id, "LookedInPortal"));
        Assert.Equal(HttpStatusCode.NoContent, await D.SayAsync(desk.Clerk, id, "doubt", "The letter names another amount."));
        Assert.Equal(HttpStatusCode.NoContent, await D.SayAsync(desk.Clerk, id, "end", "Written down by mistake."));
        Assert.Equal(HttpStatusCode.Conflict, await D.SayAsync(desk.Admin, id, "end"));

        var history = (await D.ReadAsync(desk.Admin, id)).GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(["Recorded", "Checked", "Doubted", "Ended"], history.Select(h => h.GetProperty("state").GetString()));
        Assert.Equal(("CalledBack", "Second Agent"), (history[1].GetProperty("how").GetString(), history[1].GetProperty("spokeTo").GetString()));
        Assert.All(history, h => Assert.Equal("Fictional Person", h.GetProperty("who").GetString()));
        var actions = (await desk.Admin.JsonAsync("/api/v1/audit?area=outside")).EnumerateArray().Select(a => a.GetProperty("action").GetString()).ToHashSet();
        Assert.Superset(new HashSet<string?> { "outside.insurer_added", "outside.recorded", "outside.checked", "outside.doubted", "outside.ended" }, actions);
    }

    [Fact]
    public async Task Impossible_or_private_input_is_refused_and_nothing_is_saved()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        foreach (var change in new (string, object?)[]
        {
            ("patientNumber", "12345678901"), ("patientNumber", "Ada Obi"), ("initials", "Adaobi"), ("answeredBy", "0801 234 5678"), ("reference", "DEMO-AUTH-ABCDEFGHJK"), ("answer", "No"),
            ("services", new[] { new { description = "Patient 0801-234-5678", quantity = 1 } }), ("services", Array.Empty<object>()), ("validUntil", null), ("answeredAt", DateTimeOffset.UtcNow.AddDays(1)),
        })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await desk.TryRecordAsync(desk.Facts(change))).Status);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await desk.TryRecordAsync(desk.Facts(("answer", "Approved")))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await desk.TryRecordAsync(desk.Facts(("insurerId", Guid.NewGuid())))).Status);
        Assert.Equal(0, (await desk.Clerk.JsonAsync(D.Records)).GetArrayLength());
        var id = await desk.RecordedAsync(("answer", "No"), ("amount", null), ("validUntil", null)); // a "no" can be recorded as well
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.SayAsync(desk.Clerk, id, "doubt", "Call 0801 234 5678"));
        Assert.Equal("0.00", (await D.ReadAsync(desk.Clerk, id)).GetProperty("summary").GetProperty("amount").GetString());
    }

    [Fact]
    public async Task Only_the_administrator_keeps_the_list_and_an_insurer_on_ZubeClaim_cannot_be_outside()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        using var desk = await D.OpenAsync(factory, insurer.Clinic);
        Assert.Equal(HttpStatusCode.Forbidden, (await desk.AddInsurerAsync("ZC-Fictional Other", desk.Clerk)).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await desk.AddInsurerAsync("A Real Health Company")).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await desk.AddInsurerAsync(D.InsurerName.ToUpperInvariant().Replace("ZC-FICTIONAL", "ZC-Fictional", StringComparison.Ordinal))).Status); // already there
        // A name without digits: a random one could happen to hold eleven in a row, which is refused for another reason.
        var name = "ZC-Fictional Insurer " + string.Concat(Guid.NewGuid().ToString("N").Select(c => char.IsAsciiDigit(c) ? (char)(c - '0' + 'k') : c));
        await AuthorizationDesk.OwnerAsync($"UPDATE app.organizations SET display_name = '{name}' WHERE id = '{insurer.Organization.Id}'");
        foreach (var same in new[] { name, name.Replace(" ", "  ", StringComparison.Ordinal), $"ZC-Fictional {name["ZC-Fictional ".Length..].ToUpperInvariant()}." })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await desk.AddInsurerAsync(same)).Status);
        }

        // A clinic without that contract is not told that the name exists here.
        using var elsewhere = await D.OpenAsync(factory);
        Assert.Equal(HttpStatusCode.Created, (await elsewhere.AddInsurerAsync(name)).Status);

        // When the insurer joins and signs a contract later, new answers must come from itself.
        var later = (await elsewhere.JsonIdAsync(name));
        await insurer.AddAsync("/api/v1/contracts", new { providerId = elsewhere.Clinic.Id, startsOn = AuthorizationDesk.Day(Insurer.Today) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await elsewhere.TryRecordAsync(elsewhere.Facts(("insurerId", later)))).Status);

        using var closed = await desk.Admin.PostAsync($"{D.Insurers}/{desk.InsurerId}/close");
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);
        Assert.Equal(0, (await desk.Clerk.JsonAsync(D.Insurers)).GetArrayLength());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await desk.TryRecordAsync(desk.Facts())).Status);
    }

    [Fact]
    public async Task Proof_is_scanned_locked_and_cannot_be_taken_away_or_checked_by_the_person_who_added_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var id = await desk.RecordedAsync(("way", "Letter"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await D.UploadAsync(desk.Clerk, id, "not a pdf"u8.ToArray())).Status);
        factory.Scanner.Answer = ScanAnswer.Unavailable;
        var waiting = (await D.UploadAsync(desk.Clerk, id)).File;
        var file = $"{D.Records}/{id}/files/{waiting.GetProperty("id").GetGuid()}";
        Assert.Equal("Waiting", waiting.GetProperty("scan").GetString());
        Assert.Equal(HttpStatusCode.NotFound, await desk.Colleague.StatusAsync($"{file}/content"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.CheckAsync(desk.Colleague, id, "ComparedDocument")); // still locked
        var seen = await D.VersionAsync(desk.Colleague, id);

        factory.Scanner.Answer = ScanAnswer.Clean;
        using (var scanned = await desk.Clerk.PostAsync($"{file}/scan"))
        {
            Assert.Equal(HttpStatusCode.OK, scanned.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, await desk.Colleague.StatusAsync($"{file}/content"));
        using (var removed = await desk.Clerk.SendAsync(HttpMethod.Delete, file, new { }))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, removed.StatusCode); // safe proof stays
        }

        factory.Scanner.Answer = ScanAnswer.Infected;
        var bad = (await D.UploadAsync(desk.Admin, id)).File;
        Assert.Equal("Infected", bad.GetProperty("scan").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await D.CheckAsync(desk.Admin, id, "ComparedDocument")); // added a file
        Assert.Equal(HttpStatusCode.Conflict, await D.CheckAsync(desk.Colleague, id, "ComparedDocument", version: seen)); // the proof changed since
        using (var removed = await desk.Clerk.SendAsync(HttpMethod.Delete, $"{D.Records}/{id}/files/{bad.GetProperty("id").GetGuid()}", new { }))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, await D.CheckAsync(desk.Colleague, id, "ComparedDocument"));
        factory.Scanner.Answer = ScanAnswer.Clean;
        Assert.Equal(HttpStatusCode.Conflict, (await D.UploadAsync(desk.Clerk, id)).Status); // checked, so nothing is added behind the checker's back
    }

    [Fact]
    public async Task Nobody_but_the_clinic_sees_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        using var desk = await D.OpenAsync(factory, insurer.Clinic);
        using var other = await D.OpenAsync(factory);
        var world = new World(factory);
        using var member = await MemberDesk.JoinAsync(factory, insurer);
        using var auditor = (await world.StaffAsync(insurer.Organization, StaffRole.Auditor)).Client;
        using var operatorOf = (await world.StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator)).Client;
        var id = await desk.RecordedAsync();
        var file = (await D.UploadAsync(desk.Clerk, id)).File.GetProperty("id").GetGuid();
        Assert.Equal(0, (await other.Clerk.JsonAsync(D.Records)).GetArrayLength());
        foreach (var path in new[] { $"{D.Records}/{id}", $"{D.Records}/{id}/files/{file}/content" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await other.Clerk.StatusAsync(path));
        }

        Assert.Equal(HttpStatusCode.NotFound, await D.CheckAsync(other.Clerk, id, "LookedInPortal", version: 2));
        Assert.Equal(HttpStatusCode.NotFound, await D.SayAsync(other.Clerk, id, "end", version: 2));
        Assert.Equal(HttpStatusCode.NotFound, (await D.UploadAsync(other.Clerk, id)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await other.TryRecordAsync(other.Facts(("insurerId", desk.InsurerId)))).Status);
        foreach (var client in new[] { insurer.Admin, auditor, member, operatorOf })
        {
            foreach (var path in new[] { D.Records, $"{D.Records}/{id}", D.Insurers })
            {
                Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(path));
            }
        }
    }

    [Fact]
    public async Task People_at_the_same_moment_record_once_and_check_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var (key, facts) = (Guid.NewGuid(), desk.Facts());
        var made = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => desk.TryRecordAsync(facts, null, key)));
        var id = Assert.Single(made.Select(m => m.Id).Distinct());
        var checks = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => D.CheckAsync(i % 2 == 0 ? desk.Colleague : desk.Admin, id, "LookedInPortal", version: 1)));
        Assert.Equal((1, 4), (checks.Count(c => c is HttpStatusCode.NoContent), checks.Count(c => c is HttpStatusCode.Conflict)));
        Assert.Equal(1, (await desk.Clerk.JsonAsync(D.Records)).GetArrayLength());
    }

    [Fact]
    public async Task Outside_records_have_no_way_to_decisions_payments_or_authorizations()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var id = await desk.RecordedAsync();
        // Every link between these tables and the rest of the database: only to the clinic itself.
        var links = await AuthorizationDesk.OwnerAsync("""
            SELECT string_agg(DISTINCT CASE WHEN f.relname LIKE 'outside%' THEN t.relname ELSE f.relname END, ',') FROM pg_constraint c JOIN pg_class f ON f.oid = c.conrelid JOIN pg_class t ON t.oid = c.confrelid
            WHERE c.contype = 'f' AND (f.relname LIKE 'outside%') <> (t.relname LIKE 'outside%')
            """);
        Assert.Equal("organizations", links);
        foreach (var table in new[] { "settlements", "claim_decisions", "authorization_decisions", "ledger_entries", "claim_authorizations", "claims", "authorizations", "benefit_uses", "notices" })
        {
            Assert.Equal(0L, await AuthorizationDesk.OwnerAsync($"SELECT count(*) FROM app.{table} t WHERE t::text LIKE '%{id}%'"));
        }

        // The words of the answer never claim more than the clinic knows.
        var text = (await D.ReadAsync(desk.Clerk, id)).GetRawText();
        Assert.DoesNotContain("pproved", text, StringComparison.Ordinal);
        Assert.DoesNotContain("uthoriz", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Database_keeps_the_rules_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        using var desk = await D.OpenAsync(factory, insurer.Clinic);
        using var other = await D.OpenAsync(factory);
        const string contracted = "ZC-Fictional Contracted Insurer";
        await AuthorizationDesk.OwnerAsync($"UPDATE app.organizations SET display_name = '{contracted}' WHERE id = '{insurer.Organization.Id}'");
        var id = await desk.RecordedAsync();
        var elsewhere = await other.RecordedAsync();
        await D.UploadAsync(desk.Admin, id);
        var fresh = await desk.RecordedAsync(); // still its first version, so only the number of services protects it
        var (clinic, clerk, colleague, admin) = (desk.Clinic.Id, await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Colleague), await MemberPortalTests.UserIdAsync(desk.Admin));
        string Step(string set) => $"UPDATE app.outside_records SET version = version + 1, {set} WHERE id = '{id}'";
        string Checked(Guid by, string how = "LookedInPortal") => Step($"state = 'Checked', checked_how = '{how}', checked_by = '{by}'");
        string Copy(string change) => $"""
            INSERT INTO app.outside_records SELECT (jsonb_populate_record(r, jsonb_build_object('id', gen_random_uuid(), 'creation_key', gen_random_uuid(), 'version', 1) || '{change}')).* FROM app.outside_records r WHERE r.id = '{id}'
            """;
        string AddInsurer(string name, Guid by) => $"INSERT INTO app.outside_insurers (id, provider_id, name, created_by, created_at) VALUES (gen_random_uuid(), '{clinic}', '{name}', '{by}', now())";
        foreach (var (who, state, sql) in new[]
        {
            (clerk, "42501", $"UPDATE app.outside_records SET amount = 1 WHERE id = '{id}'"), (clerk, "42501", "DELETE FROM app.outside_records"), (clerk, "42501", "DELETE FROM app.outside_events"),
            (clerk, "42501", $"INSERT INTO app.outside_events (id, record_id, record_version, state, actor_id, at) VALUES (gen_random_uuid(), '{id}', 9, 'Checked', '{colleague}', now())"),
            (clerk, "ZC003", Checked(clerk)), (clerk, "ZC003", Checked(colleague)), // my own record, or in somebody's name
            (admin, "ZC003", Checked(admin)), // added a document
            (colleague, "ZC003", $"UPDATE app.outside_records SET state = 'Checked', checked_how = 'LookedInPortal', checked_by = '{colleague}' WHERE id = '{id}'"), // skips the version
            (colleague, "23514", Checked(colleague, "Guessed")), (colleague, "23514", Checked(colleague, "CalledBack")), (colleague, "23514", Step("state = 'Doubted'")), (colleague, "ZC003", Step("reason = 'Changed quietly.'")),
            (colleague, "23514", Step("state = 'Doubted', reason = 'Call 0801 234 5678'")),
            (clerk, "ZC003", $"INSERT INTO app.outside_services (id, record_id, position, description, quantity, eye) VALUES (gen_random_uuid(), '{id}', 2, 'Another lens', 1, 'Both')"),
            (clerk, "ZC003", $"INSERT INTO app.outside_services (id, record_id, position, description, quantity, eye) VALUES (gen_random_uuid(), '{fresh}', 2, 'Another lens', 1, 'Both')"),
            (clerk, "42501", "UPDATE app.outside_services SET quantity = 9"), (clerk, "ZC003", $"DELETE FROM app.outside_files WHERE record_id = '{id}'"), (clerk, "ZC003", $"UPDATE app.outside_files SET scan = 'Infected' WHERE record_id = '{id}'"),
            (clerk, "ZC003", $"INSERT INTO app.outside_files (id, record_id, file_name, content_type, size, sha256, scan, uploaded_by, uploaded_at) VALUES (gen_random_uuid(), '{id}', 'x.pdf', 'application/pdf', 1, decode(repeat('00', 32), 'hex'), 'Clean', '{clerk}', now())"),
            (clerk, "42501", AddInsurer("ZC-Fictional Quick", clerk)), (admin, "23514", AddInsurer("A Real Company", admin)), (admin, "ZC003", AddInsurer(contracted, admin)), (admin, "23505", AddInsurer(D.InsurerName, admin)),
            (colleague, "ZC003", Copy("{}")), (clerk, "ZC003", Copy("""{"state": "Checked"}""")), (clerk, "23514", Copy("""{"reference": "DEMO-AUTH-X"}""")), (clerk, "23514", Copy("""{"initials": "ADAOBI"}""".Replace("ADAOBI", "a1", StringComparison.Ordinal))),
            (clerk, "42501", Copy($$"""{"provider_id": "{{other.Clinic.Id}}", "insurer_id": "{{other.InsurerId}}"}""")),
        })
        {
            try
            {
                await MemberPortalTests.RefusedAsync(who, clinic, state, sql);
            }
            catch (Exception problem) when (problem is Xunit.Sdk.XunitException)
            {
                Assert.Fail($"{sql}: {problem.Message}");
            }
        }

        foreach (var from in new[] { $"outside_records WHERE id = '{elsewhere}'", $"outside_services WHERE record_id = '{elsewhere}'", $"outside_events WHERE record_id = '{elsewhere}'", $"outside_people('{elsewhere}')", $"outside_insurers WHERE id = '{other.InsurerId}'" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(clerk, clinic, $"SELECT count(*) FROM app.{from}"));
        }

        var insurerAdmin = await MemberPortalTests.UserIdAsync(insurer.Admin);
        foreach (var table in new[] { "outside_records", "outside_insurers", "outside_files", "outside_events", $"outside_people('{id}')" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(insurerAdmin, insurer.Organization.Id, $"SELECT count(*) FROM app.{table}"));
        }

        Assert.Equal("Recorded", await D.StateAsync(desk.Clerk, id));
    }
}

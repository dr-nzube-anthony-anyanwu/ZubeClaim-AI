using Npgsql;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Coverage;

/// <summary>
/// The database's calculation on small tables of its own, against a slow and simple one written independently, and against the
/// function from before this change. Nothing is kept.
/// </summary>
public sealed class OpticalCalculationTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid Insurer = Guid.NewGuid();
    private static readonly DateOnly Start = new(2023, 1, 1);

    private sealed record Benefit(Guid Id, string Code, decimal? Money, int? MoneyMonths, int? Times, int? Months, bool Pairs, Guid? Larger, bool IsLarger, DateOnly? From, string[] Continues);
    private sealed record Use(Benefit Of, DateOnly Date, int Units, int Frames, int Lenses, decimal Amount);

    [Fact]
    public async Task Nested_limits_pairs_and_money_periods_agree_with_an_independent_calculation()
    {
        await using var trial = await TrialAsync();
        var random = new Random(36);
        for (var round = 0; round < 200; round++)
        {
            int? Months() => random.Next(3) == 0 ? null : random.Next(1, 31);
            string[] Continued(string code) => random.Next(2) == 0 ? [] : [code];
            decimal Money(int most) => random.Next(0, most) / 100m;
            var above = new Benefit(Guid.NewGuid(), "EYE", Money(4_000_000), Months(), null, null, false, null, true, random.Next(3) == 0 ? Start.AddDays(random.Next(0, 900)) : null, Continued("OLD-EYE"));
            var pairs = new Benefit(Guid.NewGuid(), "GLASSES", Money(2_000_000), Months(), random.Next(1, 4), random.Next(1, 31), true, above.Id, false, null, Continued("OLD-GLASSES"));
            var pieces = new Benefit(Guid.NewGuid(), "TESTS", random.Next(2) == 0 ? null : Money(2_000_000), null, random.Next(1, 4), random.Next(1, 31), false, random.Next(2) == 0 ? above.Id : null, false, null, []);
            // The same person's earlier plan version: other IDs, partly the same and partly old names.
            var oldEye = above with { Id = Guid.NewGuid(), Code = random.Next(2) == 0 ? "EYE" : "OLD-EYE" };
            var oldPairs = pairs with { Id = Guid.NewGuid(), Code = random.Next(2) == 0 ? "GLASSES" : "OLD-GLASSES", Larger = random.Next(2) == 0 ? oldEye.Id : null };
            var flat = oldEye with { Id = Guid.NewGuid(), IsLarger = false, From = null }; // the larger limit was once a simple one
            var stranger = pieces with { Id = Guid.NewGuid(), Code = "OTHER", Larger = null };
            Benefit[] all = [above, oldEye, pairs, pieces, oldPairs, flat, stranger];
            var uses = Enumerable.Range(0, random.Next(0, 12)).Select(_ => new Use(all[random.Next(all.Length)], Start.AddDays(random.Next(0, 1_200)), random.Next(1, 4),
                random.Next(0, 3), random.Next(0, 5), Money(900_000))).ToList();
            await trial.FillAsync(all, uses);
            foreach (var benefit in new[] { above, pairs, pieces })
            {
                var date = random.Next(4) == 0 && uses.Count > 0 ? uses[0].Date.AddMonths(benefit.Months ?? benefit.MoneyMonths ?? 1).AddDays(random.Next(-1, 2)) : Start.AddDays(random.Next(0, 1_300));
                var expected = Slowly(benefit, uses, all, date);
                var larger = all.SingleOrDefault(b => b.Id == benefit.Larger);
                var found = await trial.RoomAsync("room", benefit.Id, date);
                Assert.True((expected.Units, expected.Money, expected.Frames, expected.Lenses, larger is null ? null : Slowly(larger, uses, all, date).Money) == found,
                    $"round {round}, {benefit}, {date}: {string.Join("; ", uses)} gave {found}, not {expected}");
            }
        }
    }

    [Fact]
    public async Task Plans_without_the_new_settings_calculate_exactly_as_before()
    {
        await using var trial = await TrialAsync();
        var random = new Random(35);
        for (var round = 0; round < 150; round++)
        {
            var limited = random.Next(3) > 0;
            var one = new Benefit(Guid.NewGuid(), "B", random.Next(3) == 0 ? null : random.Next(0, 5_000_000) / 100m, null, limited ? random.Next(1, 5) : null, limited ? random.Next(1, 61) : null, false, null, false, null, []);
            Benefit[] all = [one, one with { Id = Guid.NewGuid() }, one with { Id = Guid.NewGuid(), Code = "C" }]; // also the same benefit in another version
            var uses = Enumerable.Range(0, random.Next(0, 10)).Select(_ => new Use(all[random.Next(3)], Start.AddDays(random.Next(0, 1_500)), random.Next(1, 4), 0, 0, random.Next(0, 2_000_000) / 100m)).ToList();
            await trial.FillAsync(all, uses);
            var date = Start.AddDays(random.Next(0, 1_500));
            var (units, money, frames, lenses, larger) = await trial.RoomAsync("room", one.Id, date);
            Assert.Equal((null, null, null), (frames, lenses, larger));
            Assert.Equal(await trial.BeforeAsync(one.Id, date), (units, money));
        }
    }

    [Theory]
    // used on, months, asked for, free again?
    [InlineData("2026-03-10", 24, "2028-03-09", false)]
    [InlineData("2026-03-10", 24, "2028-03-10", true)] // exactly 24 months later
    [InlineData("2024-02-29", 24, "2026-02-27", false)] // a leap day
    [InlineData("2024-02-29", 24, "2026-02-28", true)]
    [InlineData("2024-02-29", 48, "2028-02-28", false)]
    [InlineData("2024-02-29", 48, "2028-02-29", true)]
    [InlineData("2026-01-31", 1, "2026-02-27", false)] // the end of a shorter month
    [InlineData("2026-01-31", 1, "2026-02-28", true)]
    [InlineData("2026-12-31", 2, "2027-02-28", true)]
    [InlineData("2026-03-10", 24, "2024-03-11", false)] // care that happened earlier but is claimed later
    [InlineData("2026-03-10", 24, "2024-03-10", true)]
    public async Task Periods_begin_and_end_on_the_exact_day(string used, int months, string asked, bool free)
    {
        await using var trial = await TrialAsync();
        var (on, date) = (DateOnly.Parse(used, null), DateOnly.Parse(asked, null));
        var above = new Benefit(Guid.NewGuid(), "EYE", 100m, months, null, null, false, null, true, null, []);
        var glasses = new Benefit(Guid.NewGuid(), "GLASSES", 40m, months, 1, months, true, above.Id, false, null, []);
        await trial.FillAsync([above, glasses], [new Use(glasses, on, 1, 1, 2, 40m)]);
        Assert.Equal(free ? (null, 40m, 1, 2, 100m) : ((int?)null, 0m, 0, 0, 60m), await trial.RoomAsync("room", glasses.Id, date));
    }

    [Theory]
    [InlineData(-1, 100)] // the day before the new limit began: not counted
    [InlineData(0, 60)] // its first day
    [InlineData(200, 60)]
    public async Task A_new_larger_limit_counts_from_its_first_day(int days, int left)
    {
        await using var trial = await TrialAsync();
        var begins = new DateOnly(2027, 1, 1);
        var above = new Benefit(Guid.NewGuid(), "EYE", 100m, 24, null, null, false, null, true, begins, []);
        var glasses = new Benefit(Guid.NewGuid(), "GLASSES", 50m, 24, 1, 24, true, above.Id, false, null, []);
        await trial.FillAsync([above, glasses], [new Use(glasses, begins.AddDays(days), 1, 1, 0, 40m)]);
        var room = await trial.RoomAsync("room", glasses.Id, begins.AddDays(210));
        Assert.Equal(((decimal?)10m, 0, (decimal?)left), (room.Money, room.Frames, room.Larger)); // the benefit itself always counts
    }

    // ---------------------------------------------------------------- the independent way: try every possible period, day by day

    private static (int? Units, decimal? Money, int? Frames, int? Lenses) Slowly(Benefit b, List<Use> uses, Benefit[] all, DateOnly date)
    {
        bool Named(string? code) => code is not null && (code == b.Code || b.Continues.Contains(code));
        var mine = uses.Where(u => (Named(u.Of.Code) || (b.IsLarger && Named(all.SingleOrDefault(a => a.Id == u.Of.Larger)?.Code))) && (b.From is null || u.Date >= b.From)).ToList();
        decimal Fullest(int months, Func<Use, decimal> what)
        {
            var most = 0m;
            for (var from = date.AddMonths(-months).AddDays(-3); from <= date; from = from.AddDays(1))
            {
                if (from.AddMonths(months) > date)
                {
                    most = Math.Max(most, mine.Where(u => u.Date >= from && u.Date < from.AddMonths(months)).Sum(what));
                }
            }

            return most;
        }

        decimal? money = b.Money is not { } limit ? null
            : Math.Max(limit - (b.MoneyMonths is { } m ? Fullest(m, u => u.Amount) : mine.Where(u => u.Of.Id == b.Id || u.Of.Larger == b.Id).Sum(u => u.Amount)), 0);
        int Left(int most, Func<Use, decimal> what) => (int)Math.Max(most - Fullest(b.Months!.Value, what), 0);
        return b.Times is not { } times ? (null, money, null, null)
            : b.Pairs ? (null, money, Left(times, u => u.Frames), Left(times * GlassesParts.LensesPerPair, u => u.Lenses))
            : (Left(times, u => u.Units), money, null, null);
    }

    private static async Task<Trial> TrialAsync()
    {
        var connection = new NpgsqlConnection(TestSettings.MigrationDatabase);
        await connection.OpenAsync(Cancel);
        var transaction = await connection.BeginTransactionAsync(Cancel);
        var trial = new Trial(connection, transaction);
        await trial.RunAsync("CREATE SCHEMA trial; CREATE TABLE trial.benefits AS SELECT * FROM app.plan_benefits WITH NO DATA; CREATE TABLE trial.uses AS SELECT * FROM app.benefit_uses WITH NO DATA");
        string Move(string text) => text.Replace("app.plan_benefits", "trial.benefits", StringComparison.Ordinal).Replace("app.benefit_uses", "trial.uses", StringComparison.Ordinal);
        foreach (var name in new[] { "limit_room", "benefit_room" })
        {
            var text = (string)(await trial.RunAsync($"SELECT pg_get_functiondef('app.{name}(uuid,uuid,date,uuid,boolean)'::regprocedure)"))!;
            await trial.RunAsync(Move(text).Replace("app.limit_room", "trial.limit_room", StringComparison.Ordinal).Replace("app.benefit_room", "trial.room", StringComparison.Ordinal));
        }

        // The version that existing plans were calculated with, straight from its migration.
        var source = await File.ReadAllTextAsync(Path.Combine(Repository.Root, "backend", "src", "ZubeClaim.Infrastructure", "Migrations", "20261229213500_AuthorizationSecurity.cs"), Cancel);
        var start = source.IndexOf("CREATE OR REPLACE FUNCTION app.benefit_room(", StringComparison.Ordinal);
        await trial.RunAsync(Move(source[start..(source.IndexOf("FROM b $$;", start, StringComparison.Ordinal) + 10)]).Replace("app.benefit_room", "trial.before", StringComparison.Ordinal));
        return trial;
    }

    private sealed class Trial(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public async Task<object?> RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return await command.ExecuteScalarAsync(Cancel);
        }

        public async Task FillAsync(Benefit[] benefits, List<Use> uses)
        {
            static string Value(object? value) => value switch
            {
                null => "NULL", bool b => b ? "true" : "false", DateOnly d => $"'{d:yyyy-MM-dd}'", decimal m => m.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string[] list => $"ARRAY[{string.Join(',', list.Select(x => $"'{x}'"))}]::text[]", int i => i.ToString(System.Globalization.CultureInfo.InvariantCulture), _ => $"'{value}'",
            };
            var sql = "DELETE FROM trial.benefits; DELETE FROM trial.uses;";
            foreach (var b in benefits)
            {
                sql += "INSERT INTO trial.benefits (id, insurer_id, code, name, amount_limit, money_months, times, every_months, counting, larger_id, is_larger, counts_from, continues) VALUES ("
                    + string.Join(',', new object?[] { b.Id, Insurer, b.Code, b.Code, b.Money, b.MoneyMonths, b.Times, b.Months, b.Pairs ? "Pairs" : "Pieces", b.Larger, b.IsLarger, b.From, b.Continues }.Select(Value)) + ");";
            }

            foreach (var u in uses)
            {
                sql += "INSERT INTO trial.uses (member_id, insurer_id, benefit_id, larger_id, benefit_code, service_date, units, frames, lenses, amount, claim_id) VALUES ("
                    + string.Join(',', new object?[] { Member, Insurer, u.Of.Id, u.Of.Larger, u.Of.Code, u.Date, u.Units, u.Frames, u.Lenses, u.Amount, Guid.NewGuid() }.Select(Value)) + ");";
            }

            await RunAsync(sql);
        }

        public async Task<(int? Units, decimal? Money, int? Frames, int? Lenses, decimal? Larger)> RoomAsync(string function, Guid benefit, DateOnly date)
        {
            await using var command = new NpgsqlCommand($"SELECT units_left, amount_left, frames_left, lenses_left, larger_left FROM trial.{function}('{Member}', '{benefit}', '{date:yyyy-MM-dd}', NULL, false)", connection);
            await using var row = await command.ExecuteReaderAsync(Cancel);
            Assert.True(await row.ReadAsync(Cancel));
            return (row[0] as int?, row[1] as decimal?, row[2] as int?, row[3] as int?, row[4] as decimal?);
        }

        public async Task<(int? Units, decimal? Money)> BeforeAsync(Guid benefit, DateOnly date)
        {
            await using var command = new NpgsqlCommand($"SELECT units_left, amount_left FROM trial.before('{Member}', '{benefit}', '{date:yyyy-MM-dd}', NULL, false)", connection);
            await using var row = await command.ExecuteReaderAsync(Cancel);
            Assert.True(await row.ReadAsync(Cancel));
            return (row[0] as int?, row[1] as decimal?);
        }

        public async ValueTask DisposeAsync()
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await connection.DisposeAsync();
        }
    }
}

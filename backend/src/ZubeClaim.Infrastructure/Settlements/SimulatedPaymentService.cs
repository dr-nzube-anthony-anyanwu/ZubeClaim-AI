using System.Security.Cryptography;
using Npgsql;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Settlements;
using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Infrastructure.Settlements;

/// <summary>
/// PRETEND MONEY ONLY. It keeps its own books in the "paysim" schema, as a real payment company would, and behaves
/// badly on purpose so we can prove that our side copes:
/// an amount ending in .13 is refused the first time, and one ending in .77 is paid but the first answer is lost.
/// </summary>
public sealed class SimulatedPaymentService(NpgsqlDataSource source, IActorAccessor actors) : IPaymentService
{
    public const string ReferencePrefix = "SIMULATED-";

    public Task<PaymentResult> SendAsync(PaymentOrder order, CancellationToken cancellationToken) =>
        RunAsync(async (connection, transaction) =>
        {
            if (await FindAsync(connection, transaction, order.Key, cancellationToken) is { } earlier)
            {
                return earlier.Amount == order.Amount && earlier.Kind == order.Kind
                    ? new PaymentResult(PaymentAnswer.Paid, earlier.Reference)
                    : new PaymentResult(PaymentAnswer.Refused);
            }

            var kobo = order.Amount - decimal.Truncate(order.Amount);
            if (kobo == 0.13m && !await WasRefusedAsync(connection, transaction, order.Key, cancellationToken))
            {
                await using var refuse = Command(connection, transaction, "INSERT INTO paysim.refusals (key, payer_id) VALUES ($1, $2)", order.Key, order.PayerId);
                await refuse.ExecuteNonQueryAsync(cancellationToken);
                return new PaymentResult(PaymentAnswer.Refused);
            }

            // Two identical orders at the same moment: only one row can exist for a key.
            await using var pay = Command(connection, transaction,
                "INSERT INTO paysim.payments (key, payer_id, payee_id, kind, amount, reference) VALUES ($1, $2, $3, $4, $5, $6) ON CONFLICT (key) DO NOTHING",
                order.Key, order.PayerId, order.PayeeId, order.Kind.ToString(), order.Amount,
                ReferencePrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
            await pay.ExecuteNonQueryAsync(cancellationToken);
            var paid = await FindAsync(connection, transaction, order.Key, cancellationToken);
            return kobo == 0.77m || paid is null
                ? new PaymentResult(PaymentAnswer.NoAnswer)
                : new PaymentResult(PaymentAnswer.Paid, paid.Reference);
        }, cancellationToken);

    public Task<PaymentResult> FindAsync(Guid key, CancellationToken cancellationToken) =>
        RunAsync(async (connection, transaction) => await FindAsync(connection, transaction, key, cancellationToken) is { } found
            ? new PaymentResult(PaymentAnswer.Paid, found.Reference)
            : new PaymentResult(PaymentAnswer.NotFound), cancellationToken);

    public Task<IReadOnlyList<ServicePayment>> ListAsync(Guid payerId, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<ServicePayment>>(async (connection, transaction) =>
        {
            await using var command = Command(connection, transaction, "SELECT key, kind, amount, reference FROM paysim.payments WHERE payer_id = $1", payerId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var payments = new List<ServicePayment>();
            while (await reader.ReadAsync(cancellationToken))
            {
                payments.Add(Read(reader));
            }

            return payments;
        }, cancellationToken);

    private static async Task<ServicePayment?> FindAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid key, CancellationToken cancellationToken)
    {
        await using var command = Command(connection, transaction, "SELECT key, kind, amount, reference FROM paysim.payments WHERE key = $1", key);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Read(reader) : null;
    }

    private static async Task<bool> WasRefusedAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid key, CancellationToken cancellationToken)
    {
        await using var command = Command(connection, transaction, "SELECT EXISTS (SELECT FROM paysim.refusals WHERE key = $1)", key);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private static ServicePayment Read(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), Enum.Parse<SettlementKind>(reader.GetString(1)), reader.GetDecimal(2), reader.GetString(3));

    private static NpgsqlCommand Command(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params object[] values)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }

        return command;
    }

    // Its own connection and transaction, like a separate company: it does not roll back when we do.
    private async Task<T> RunAsync<T>(Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> work, CancellationToken cancellationToken)
    {
        var actor = actors.Current ?? throw new InvalidOperationException("Nobody is signed in.");
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var identity = Command(connection, transaction,
            "SELECT set_config('app.user_id', $1, true), set_config('app.org_id', $2, true)",
            actor.UserId.ToString(), actor.Organization?.Id.ToString() ?? string.Empty);
        await identity.ExecuteNonQueryAsync(cancellationToken);
        var result = await work(connection, transaction);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

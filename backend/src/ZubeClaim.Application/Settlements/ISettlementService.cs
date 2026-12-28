using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Application.Settlements;

public sealed record PayableView(Guid ClaimId, string Clinic, string MemberNumber, ClaimState State, decimal Amount);
public sealed record SettlementView(Guid Id, Guid ClaimId, string Clinic, string MemberNumber, SettlementKind Kind, Guid? ReversesId, decimal Amount,
    SettlementState State, string? Reason, string? Reference, bool PreparedByMe, DateTimeOffset PreparedAt, DateTimeOffset? CompletedAt);
public sealed record LedgerLineView(Guid SettlementId, LedgerAccount Account, decimal Amount, DateTimeOffset At);
public sealed record LedgerView(decimal ClaimsCost, decimal SimulatedBank, decimal Total, IReadOnlyList<LedgerLineView> Entries);
public sealed record ReconciliationView(int Matched, IReadOnlyList<Difference> Differences);

public interface ISettlementService
{
    Task<IReadOnlyList<PayableView>> ListPayableAsync(Actor actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<SettlementView>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid?> PrepareAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
    Task<Guid?> PrepareReversalAsync(Actor actor, Guid settlementId, string reason, CancellationToken cancellationToken);
    Task<SettlementState?> AuthorizeAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken);

    /// <summary>Asks the payment service what happened to a payment whose answer never arrived.</summary>
    Task<SettlementState?> CheckAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken);
    Task<bool> CancelAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken);
    Task<LedgerView> GetLedgerAsync(Actor actor, CancellationToken cancellationToken);
    Task<ReconciliationView> ReconcileAsync(Actor actor, CancellationToken cancellationToken);
    Task<decimal> GetSecondApprovalAboveAsync(Actor actor, CancellationToken cancellationToken);
    Task SetSecondApprovalAboveAsync(Actor actor, decimal amount, CancellationToken cancellationToken);
}

public sealed record PaymentOrder(Guid Key, Guid PayerId, Guid PayeeId, SettlementKind Kind, decimal Amount);

public enum PaymentAnswer
{
    Paid,
    Refused,

    /// <summary>The service has never seen this key.</summary>
    NotFound,

    /// <summary>No usable answer. The payment may or may not have happened.</summary>
    NoAnswer,
}

public sealed record PaymentResult(PaymentAnswer Answer, string? Reference = null);

/// <summary>
/// A payment service. The only implementation is a simulation; connecting a real one is outside this project
/// (ADR-006). Sending the same key again must return the first result and never pay again.
/// </summary>
public interface IPaymentService
{
    Task<PaymentResult> SendAsync(PaymentOrder order, CancellationToken cancellationToken);
    Task<PaymentResult> FindAsync(Guid key, CancellationToken cancellationToken);
    Task<IReadOnlyList<ServicePayment>> ListAsync(Guid payerId, CancellationToken cancellationToken);
}

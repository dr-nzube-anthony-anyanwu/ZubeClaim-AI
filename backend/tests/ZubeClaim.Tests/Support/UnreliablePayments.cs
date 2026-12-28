using ZubeClaim.Application.Settlements;
using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Tests.Support;

public sealed class PaymentSwitch
{
    public bool IsDown { get; set; }
}

/// <summary>The simulated service, with a switch that makes it unreachable before anything is sent.</summary>
public sealed class UnreliablePayments(IPaymentService real, PaymentSwitch power) : IPaymentService
{
    public Task<PaymentResult> SendAsync(PaymentOrder order, CancellationToken cancellationToken) =>
        power.IsDown ? throw new TimeoutException("CANARY-PAYMENT-DETAIL") : real.SendAsync(order, cancellationToken);

    public Task<PaymentResult> FindAsync(Guid key, CancellationToken cancellationToken) => real.FindAsync(key, cancellationToken);
    public Task<IReadOnlyList<ServicePayment>> ListAsync(Guid payerId, CancellationToken cancellationToken) => real.ListAsync(payerId, cancellationToken);
}

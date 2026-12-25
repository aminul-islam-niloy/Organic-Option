using System.Collections.Concurrent;
using OrganicOption.Common.Contracts;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>Stands in for SSLCommerz. Off until a test needs it, because the other tests pay by hand (BR-95).</summary>
public sealed class FakeMobileBanking : IMobileBankingGateway
{
    private readonly ConcurrentDictionary<Guid, MobileBankingLookup> _payments = new();

    public bool IsConfigured { get; set; }
    public ConcurrentDictionary<Guid, decimal> Amounts { get; } = new();
    /// <summary>Every refund that was sent, with the bank transaction and the amount.</summary>
    public ConcurrentQueue<(string Bank, decimal Amount)> Refunds { get; } = new();
    public Func<GatewayRefund> OnRefund { get; set; } = Accepted;
    public GatewayRefundState RefundState { get; set; } = GatewayRefundState.Processing;

    public static GatewayRefund Accepted() => new(GatewayRefundState.Processing, $"ref-{Guid.NewGuid():N}"[..16], null);

    public Task<MobileBankingSessionResult> CreateSessionAsync(MobileBankingSessionRequest request, CancellationToken cancellationToken)
    {
        Amounts[request.PaymentId] = request.Amount;
        _payments[request.PaymentId] = new(MobileBankingState.Pending, null, 0, "BDT", false, null, "{}");
        return Task.FromResult(new MobileBankingSessionResult($"s-{request.PaymentId:N}", $"https://pay.test/{request.PaymentId}"));
    }

    /// <summary>The customer finishes on the page of SSLCommerz.</summary>
    public void Set(Guid paymentId, MobileBankingState state, bool risky = false, decimal? amount = null) =>
        _payments[paymentId] = new(state, state == MobileBankingState.Paid ? Bank(paymentId) : null, amount ?? Amounts[paymentId], "BDT", risky, null, "{}");

    public static string Bank(Guid paymentId) => $"bank-{paymentId:N}";

    public Task<MobileBankingLookup> FindAsync(Guid paymentId, CancellationToken cancellationToken) =>
        Task.FromResult(_payments.GetValueOrDefault(paymentId) ?? new(MobileBankingState.Unknown, null, 0, "BDT", false, null, "{}"));

    public Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken)
    {
        var found = _payments[Guid.ParseExact(validationId, "N")];
        return Task.FromResult(new MobileBankingValidation(found.State == MobileBankingState.Paid, validationId, found.BankTransactionId, found.Amount, "BDT", "VALID", "{}", found.IsRisky));
    }

    public Task<GatewayRefund> RefundAsync(string bankTransactionId, decimal amount, string orderNo, Guid refundId, CancellationToken cancellationToken)
    {
        Refunds.Enqueue((bankTransactionId, amount));
        return Task.FromResult(OnRefund());
    }

    public Task<GatewayRefund> GetRefundAsync(string reference, CancellationToken cancellationToken) => Task.FromResult(new GatewayRefund(RefundState, reference, null));
}

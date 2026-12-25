using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations.Payments;
using OrganicOption.Shared.Exceptions;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>The answers are the ones the sandbox gave on 2026-12-25.</summary>
public class SslCommerzGatewayTests
{
    private const string Paid = """{"status":"VALIDATED","tran_id":"t","amount":"122.00","currency":"BDT","bank_tran_id":"B1","risk_level":"0","error":""}""";
    private const string Failed = """{"status":"FAILED","tran_id":"t","amount":"122.00","currency":"BDT","bank_tran_id":"B0","risk_level":"0","error":"failed"}""";

    [Theory]
    [InlineData("""{"status":"INVALID","tran_id":"t"}""", MobileBankingState.Unknown)]
    [InlineData("""{"status":"PENDING","tran_id":"t"}""", MobileBankingState.Pending)]
    [InlineData(Failed, MobileBankingState.Failed)]
    [InlineData("""{"status":"CANCELLED","tran_id":"t"}""", MobileBankingState.Cancelled)]
    [InlineData(Paid, MobileBankingState.Paid)]
    [InlineData(Paid + "," + Failed, MobileBankingState.Paid)] // two tries on the hosted page: the money counts
    [InlineData("", MobileBankingState.Unknown)]
    public async Task Lookup_reads_the_state(string tries, MobileBankingState expected)
    {
        var found = await Gateway(Answer($$"""{"APIConnect":"DONE","element":[{{tries}}]}""")).FindAsync(Guid.NewGuid(), default);

        Assert.Equal(expected, found.State);
        if (expected != MobileBankingState.Paid) return;
        Assert.Equal(("B1", 122m, "BDT", false), (found.BankTransactionId, found.Amount, found.Currency, found.IsRisky));
    }

    [Fact]
    public async Task Lookup_knows_a_risky_payment()
    {
        var found = await Gateway(Answer("""{"APIConnect":"DONE","element":[{"status":"VALID","amount":"1,122.00","risk_level":"1"}]}""")).FindAsync(Guid.NewGuid(), default);

        Assert.True(found.IsRisky);
        Assert.Equal(1122m, found.Amount);
    }

    [Fact]
    public async Task Refund_that_is_accepted_is_on_its_way()
    {
        var bank = Answer("""{"APIConnect":"DONE","status":"success","errorReason":"","refund_ref_id":"843445f71631f"}""");
        var refund = await Gateway(bank).RefundAsync("B 1", 122m, "OO-1", Guid.NewGuid(), default);

        Assert.Equal(new GatewayRefund(GatewayRefundState.Processing, "843445f71631f", null), refund);
        Assert.Contains("bank_tran_id=B%201&", bank.Asked);
        Assert.Contains("refund_amount=122.00&", bank.Asked);
        Assert.Equal(1, bank.Requests);
    }

    [Theory]
    [InlineData("""{"APIConnect":"DONE","status":"failed","errorReason":"Refund amount must not be more"}""", GatewayRefundState.Refused)]
    [InlineData("""{"APIConnect":"INVALID_REQUEST"}""", GatewayRefundState.Refused)]
    [InlineData("""{"APIConnect":"DONE","status":"success"}""", GatewayRefundState.Unknown)] // accepted without a reference: a person looks
    [InlineData("<html>", GatewayRefundState.Unknown)]
    public async Task Refund_that_is_not_clearly_accepted(string answer, GatewayRefundState expected) =>
        Assert.Equal(expected, (await Gateway(Answer(answer)).RefundAsync("B1", 1, "OO-1", Guid.NewGuid(), default)).State);

    [Theory]
    [InlineData(HttpRequestError.ConnectionError, GatewayRefundState.Refused)] // never got there
    [InlineData(HttpRequestError.ResponseEnded, GatewayRefundState.Unknown)] // may have got there
    public async Task Refund_without_an_answer(HttpRequestError error, GatewayRefundState expected)
    {
        var bank = new FakeBank(() => throw new HttpRequestException(error));

        Assert.Equal(expected, (await Gateway(bank).RefundAsync("B1", 1, "OO-1", Guid.NewGuid(), default)).State);
        Assert.Equal(1, bank.Requests);
    }

    [Fact]
    public async Task Refund_that_takes_too_long_is_unknown() =>
        Assert.Equal(GatewayRefundState.Unknown, (await Gateway(new FakeBank(() => throw new TaskCanceledException())).RefundAsync("B1", 1, "OO-1", Guid.NewGuid(), default)).State);

    [Theory]
    [InlineData("processing", GatewayRefundState.Processing)]
    [InlineData("refunded", GatewayRefundState.Refunded)]
    [InlineData("cancelled", GatewayRefundState.Refused)]
    [InlineData("failed", GatewayRefundState.Unknown)] // "Unknown Refund Ref ID": says nothing about the money
    public async Task Refund_state(string status, GatewayRefundState expected) =>
        Assert.Equal(expected, (await Gateway(Answer($$"""{"APIConnect":"DONE","status":"{{status}}"}""")).GetRefundAsync("x1", default)).State);

    [Theory]
    [InlineData(1, true)] // seen in the sandbox: the connection ends, the next try works
    [InlineData(2, false)]
    public async Task Payment_page_is_tried_twice(int lost, bool opened)
    {
        var left = lost;
        var bank = new FakeBank(() => left-- > 0
            ? throw new HttpRequestException(HttpRequestError.ResponseEnded)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"status":"SUCCESS","sessionkey":"S1","GatewayPageURL":"https://pay"}""") });
        var open = () => Gateway(bank).CreateSessionAsync(new MobileBankingSessionRequest(Guid.NewGuid(), "OO-1", 100, "bdt", "Test", "", "01711000000", "Road 1", "Dhaka", "s", "f", "c", "i"), default);

        if (opened) Assert.Equal("https://pay", (await open()).GatewayUrl);
        else Assert.Equal(PaymentServiceMessages.NoAnswer, (await Assert.ThrowsAsync<ServiceUnavailableException>(open)).Message);
        Assert.Equal(2, bank.Requests);
    }

    [Fact]
    public async Task Check_without_an_answer_is_not_valid() =>
        Assert.False((await Gateway(new FakeBank(() => throw new HttpRequestException(HttpRequestError.ConnectionError))).ValidateAsync("v1", default)).IsValid);

    private static SslCommerzGateway Gateway(FakeBank bank) =>
        new(new HttpClient(bank), Options.Create(new SslCommerzOptions { StoreId = "store", StorePassword = "secret" }), NullLogger<SslCommerzGateway>.Instance);

    private static FakeBank Answer(string json) => new(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });

    private sealed class FakeBank(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public string Asked { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Asked = request.RequestUri!.AbsoluteUri;
            return Task.FromResult(answer());
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-106: payments through SSLCommerz that hang, come late, come twice or look risky, and refunds.</summary>
[Collection(ApiCollection.Name)]
public sealed class SslCommerzTests : IDisposable
{
    private const double Lat = 23.1000, Lon = 89.1000; // away from the places of the other tests

    private static readonly object Target = new
    {
        latitude = Lat, longitude = Lon, recipientName = "Test Customer", recipientPhone = "01711000000",
        address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" }
    };

    private readonly ApiFixture _fixture;
    private FakeMobileBanking Bank => _fixture.Api.MobileBanking;

    public SslCommerzTests(ApiFixture fixture)
    {
        _fixture = fixture;
        if (DockerProbe.Missing is null) Bank.IsConfigured = true;
    }

    public void Dispose()
    {
        if (DockerProbe.Missing is not null) return;
        (Bank.IsConfigured, Bank.OnRefund, Bank.RefundState) = (false, FakeMobileBanking.Accepted, GatewayRefundState.Processing);
        Bank.Refunds.Clear();
    }

    private async Task<(Person Customer, Guid Order, Guid Product)> OrderAsync()
    {
        var (farm, customer) = (await _fixture.FarmAsync(Lat, Lon), await _fixture.CustomerAsync());
        var product = await _fixture.ProductAsync(farm, 100, 20);
        await _fixture.PutInCartAsync(customer, product, 2);
        var placed = (await _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = "mobile_banking" }, customer.Token)).Ok();
        return (customer, placed.GetProperty("orderId").GetGuid(), product);
    }

    private async Task<Guid> PageAsync(Person customer, Guid order) =>
        (await _fixture.Api.PostAsync($"CustomerPayment/CreateSession/{order}", null, customer.Token)).Ok().GetProperty("paymentId").GetGuid();

    private async Task<(Person Customer, Guid Order, Guid Payment, Guid Product)> OpenAsync()
    {
        var (customer, order, product) = await OrderAsync();
        return (customer, order, await PageAsync(customer, order), product);
    }

    private async Task<T> SendAsync<T>(IRequest<T> request)
    {
        await using var scope = _fixture.Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private Task<(OrderStatus, PaymentStatus)> StateAsync(Guid order) =>
        _fixture.DbAsync(async db => { var o = await db.Orders.AsNoTracking().SingleAsync(x => x.Id == order); return (o.Status, o.PaymentStatus); });

    private Task<Payment> PaymentAsync(Guid id) => _fixture.DbAsync(db => db.Payments.AsNoTracking().Include(p => p.Parts).SingleAsync(p => p.Id == id));

    private Task<int> OlderAsync(Guid payment, int minutes) => _fixture.DbAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE sales.\"Payments\" SET \"CreatedDateTime\" = \"CreatedDateTime\" - {minutes} * interval '1 minute', \"AskedAt\" = NULL WHERE \"Id\" = {payment}"));

    private Task<int> OrderOlderAsync(Guid order) => _fixture.DbAsync(db => db.Database.ExecuteSqlAsync($"UPDATE sales.\"Orders\" SET \"PlacedAt\" = \"PlacedAt\" - interval '2 hours' WHERE \"Id\" = {order}"));

    private Task<Answer> RefundAsync(Guid payment, bool checkedNotSent = false) =>
        _fixture.Api.PostAsync("AdminPayment/Refund", new { paymentId = payment, checkedNotSent }, ApiFixture.AdminToken);

    private Task<int> MessagesAsync(Person person, NotificationType type) => _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == person.Id && n.Type == type));

    /// <summary>Paid, then cancelled by the customer: the money waits to go back.</summary>
    private async Task<(Person Customer, Guid Order, Guid Payment)> ToRefundAsync()
    {
        var (customer, order, payment, _) = await OpenAsync();
        Bank.Set(payment, MobileBankingState.Paid);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{order}", null, customer.Token)).Ok();
        Assert.Equal(200, (await _fixture.Api.PostAsync("CustomerOrder/Cancel", new { orderId = order, reason = "Changed my mind" }, customer.Token)).Status);
        Assert.Equal((OrderStatus.Cancelled, PaymentStatus.RefundPending), await StateAsync(order));
        return (customer, order, payment);
    }

    [DockerFact]
    public async Task Customer_who_never_came_back_is_found_by_the_worker()
    {
        var (_, order, payment, _) = await OpenAsync();
        await OlderAsync(payment, 5);
        await SendAsync(new CheckWaitingPaymentsCommand());
        Assert.Equal((OrderStatus.PendingPayment, PaymentStatus.Unpaid), await StateAsync(order)); // still open: nothing changes

        Bank.Set(payment, MobileBankingState.Paid);
        await SendAsync(new CheckWaitingPaymentsCommand());
        Assert.Equal(OrderStatus.PendingPayment, (await StateAsync(order)).Item1); // asked a moment ago
        await OlderAsync(payment, 0);
        await SendAsync(new CheckWaitingPaymentsCommand());

        Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), await StateAsync(order));
        Assert.Equal((PaymentRecordStatus.Succeeded, FakeMobileBanking.Bank(payment)), ((await PaymentAsync(payment)).Status, (await PaymentAsync(payment)).ProviderPaymentId));
    }

    [DockerFact]
    public async Task Late_order_is_asked_once_more_before_it_is_cancelled()
    {
        var (_, paidOrder, paid, _) = await OpenAsync();
        var (_, openOrder, _, _) = await OpenAsync();
        Bank.Set(paid, MobileBankingState.Paid);
        await OrderOlderAsync(paidOrder);
        await OrderOlderAsync(openOrder);

        await SendAsync(new ExpireUnpaidOrdersCommand());

        Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), await StateAsync(paidOrder));
        Assert.Equal((OrderStatus.Cancelled, PaymentStatus.Unpaid), await StateAsync(openOrder));
    }

    [DockerFact]
    public async Task Money_that_comes_after_the_end_goes_back()
    {
        var (customer, order, payment, _) = await OpenAsync();
        await OrderOlderAsync(order);
        await SendAsync(new ExpireUnpaidOrdersCommand());
        Assert.Equal((PaymentRecordStatus.Cancelled, OrderStatus.Cancelled), ((await PaymentAsync(payment)).Status, (await StateAsync(order)).Item1));

        Bank.Set(payment, MobileBankingState.Paid);
        await OlderAsync(payment, 30);
        await SendAsync(new CheckWaitingPaymentsCommand());

        Assert.Equal((OrderStatus.Cancelled, PaymentStatus.RefundPending), await StateAsync(order));
        Assert.Equal(GatewayRefundState.Processing.ToString(), (await RefundAsync(payment)).Ok().GetProperty("state").GetString(), ignoreCase: true);
        Assert.Contains(Bank.Refunds, r => r == (FakeMobileBanking.Bank(payment), Bank.Amounts[payment]));
        Assert.Equal(0, await MessagesAsync(customer, NotificationType.PaymentRefunded)); // on its way, not back yet
    }

    [DockerFact]
    public async Task Failed_try_can_still_be_paid_and_a_second_payment_goes_back()
    {
        var (customer, order, first, _) = await OpenAsync();
        Bank.Set(first, MobileBankingState.Failed);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{order}", null, customer.Token)).Ok();
        Assert.Equal((OrderStatus.PendingPayment, PaymentStatus.Unpaid), await StateAsync(order));

        var second = await PageAsync(customer, order);
        Assert.NotEqual(first, second);
        Bank.Set(second, MobileBankingState.Paid);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{order}", null, customer.Token)).Ok();
        Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), await StateAsync(order));

        Bank.Set(first, MobileBankingState.Paid); // the page of the first try was still open
        await OlderAsync(first, 30);
        await SendAsync(new CheckWaitingPaymentsCommand());

        Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), await StateAsync(order)); // the order goes on
        Assert.True(Assert.Single((await PaymentAsync(first)).Parts).PaidTwice);
        Assert.False(Assert.Single((await PaymentAsync(second)).Parts).PaidTwice);
        Assert.Equal(400, (await RefundAsync(second)).Status); // the good one stays
        (await RefundAsync(first)).Ok();
        Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), await StateAsync(order));
    }

    [DockerFact]
    public async Task Refund_is_sent_once_and_followed_until_the_money_is_back()
    {
        var (customer, order, payment) = await ToRefundAsync();

        var answers = await Task.WhenAll(RefundAsync(payment), RefundAsync(payment)); // two admins at the same moment
        Assert.Equal(new[] { 200, 409 }, answers.Select(a => a.Status).Order());
        Assert.Equal(409, (await RefundAsync(payment, checkedNotSent: true)).Status);
        Assert.Single(Bank.Refunds);

        await _fixture.DbAsync(db => db.PaymentOrders.Where(p => p.PaymentId == payment).ExecuteUpdateAsync(s => s.SetProperty(p => p.RefundAskedAt, DateTimeOffset.UtcNow.AddHours(-2))));
        await SendAsync(new FollowRefundsCommand());
        Assert.Equal(PaymentStatus.RefundPending, (await StateAsync(order)).Item2); // SSLCommerz still works on it

        Bank.RefundState = GatewayRefundState.Refunded;
        await _fixture.DbAsync(db => db.PaymentOrders.Where(p => p.PaymentId == payment).ExecuteUpdateAsync(s => s.SetProperty(p => p.RefundAskedAt, DateTimeOffset.UtcNow.AddHours(-2))));
        await SendAsync(new FollowRefundsCommand());

        Assert.Equal((OrderStatus.Cancelled, PaymentStatus.Refunded), await StateAsync(order));
        Assert.Equal(PaymentRecordStatus.Refunded, (await PaymentAsync(payment)).Status);
        Assert.Equal(1, await MessagesAsync(customer, NotificationType.PaymentRefunded));
        Assert.Single(Bank.Refunds);
    }

    [DockerFact]
    public async Task Refund_without_an_answer_is_not_sent_again_until_an_admin_looked()
    {
        var (_, _, payment) = await ToRefundAsync();
        Bank.OnRefund = () => new GatewayRefund(GatewayRefundState.Unknown, null, "No answer");
        Assert.Equal("unknown", (await RefundAsync(payment)).Ok().GetProperty("state").GetString());

        Assert.Equal(409, (await RefundAsync(payment)).Status);
        Assert.Single(Bank.Refunds);

        Bank.OnRefund = FakeMobileBanking.Accepted;
        Assert.Equal("processing", (await RefundAsync(payment, checkedNotSent: true)).Ok().GetProperty("state").GetString());
        Assert.Equal(2, Bank.Refunds.Count);
    }

    [DockerFact]
    public async Task Refused_refund_can_be_tried_again()
    {
        var (_, _, payment) = await ToRefundAsync();
        Bank.OnRefund = () => new GatewayRefund(GatewayRefundState.Refused, null, "Not enough balance");
        var refused = (await RefundAsync(payment)).Ok();
        Assert.Equal(("refused", "Not enough balance", 0m), (refused.GetProperty("state").GetString(), refused.GetProperty("reason").GetString(), refused.GetProperty("amount").GetDecimal()));

        Bank.OnRefund = FakeMobileBanking.Accepted;
        Assert.Equal("processing", (await RefundAsync(payment)).Ok().GetProperty("state").GetString());
    }

    [DockerTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Risky_payment_waits_for_an_admin(bool confirm)
    {
        var (customer, order, payment, _) = await OpenAsync();
        Bank.Set(payment, MobileBankingState.Paid, risky: true);
        var seen = (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{order}", null, customer.Token)).Ok();
        Assert.Equal("checking", seen.GetProperty("paymentStatus").GetString());
        Assert.Equal((OrderStatus.PendingPayment, PaymentStatus.Checking), await StateAsync(order));
        await OrderOlderAsync(order);
        await SendAsync(new ExpireUnpaidOrdersCommand());
        Assert.Equal(OrderStatus.PendingPayment, (await StateAsync(order)).Item1); // the time to pay stands still

        var admin = await _fixture.PersonAsync(UserRoles.Admin, AppRoles.Admin); // the review keeps who decided
        (await _fixture.Api.PostAsync("AdminPayment/Review", new { paymentId = payment, confirm, reason = "The number does not answer" }, admin.Token)).Ok();

        Assert.Equal(confirm ? (OrderStatus.Placed, PaymentStatus.Paid) : (OrderStatus.Cancelled, PaymentStatus.RefundPending), await StateAsync(order));
        Assert.Equal(PaymentRecordStatus.Succeeded, (await PaymentAsync(payment)).Status);
        Assert.Equal(confirm ? 400 : 200, (await RefundAsync(payment)).Status);
    }

    [DockerFact]
    public async Task Wrong_amount_delivers_nothing()
    {
        var (customer, order, payment, _) = await OpenAsync();
        Bank.Set(payment, MobileBankingState.Paid, amount: 1);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{order}", null, customer.Token)).Ok();

        Assert.Equal((OrderStatus.PendingPayment, PaymentStatus.Unpaid), await StateAsync(order));
        Assert.Equal(PaymentRecordStatus.Failed, (await PaymentAsync(payment)).Status);
    }
}

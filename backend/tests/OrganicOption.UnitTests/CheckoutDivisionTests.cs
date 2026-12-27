using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.CouponLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-99: one checkout, several orders. Coupon and wallet are divided so that no poisha is lost.</summary>
public class CheckoutDivisionTests
{
    [Fact]
    public void The_parts_always_add_up()
    {
        Assert.Equal(new[] { 33.33m, 33.34m, 33.33m }, MoneySplit.Divide(100, new[] { 1m, 1m, 1m }));
        Assert.Equal(new[] { 100m }, MoneySplit.Divide(100, new[] { 7m }));
        Assert.Equal(new[] { 0m, 0m }, MoneySplit.Divide(0, new[] { 0m, 0m }));

        var random = new Random(99);
        for (var round = 0; round < 2000; round++)
        {
            var weights = Enumerable.Range(0, random.Next(1, 7)).Select(_ => random.Next(0, 5) == 0 ? 0 : random.Next(1, 100_000) / 100m).ToList();
            var amount = Math.Min(random.Next(0, 300_000) / 100m, weights.Sum());
            var parts = MoneySplit.Divide(amount, weights);
            Assert.Equal(amount, parts.Sum());
            Assert.All(parts.Zip(weights), p => Assert.True(p.First >= 0 && p.First <= p.Second && p.First == decimal.Round(p.First, 2), $"{p.First} of {p.Second}"));
        }
    }

    private static CartLine Line(Guid shopId, double km, decimal price, decimal quantity = 1)
    {
        var product = new Product
        {
            Id = Guid.NewGuid(), ShopId = shopId, Name = "P", UnitPrice = price, Unit = ProductUnit.Kg, StockQuantity = 100, MinOrderQuantity = 1, IsAvailable = true,
            Status = ProductStatus.Active, ExpiresAt = DateTimeOffset.UtcNow.AddDays(2), Category = new ProductCategory { DeliveryClass = DeliveryClass.Standard },
            Shop = new Shop { Id = shopId, Name = shopId.ToString(), Status = ShopStatus.Active, IsOpen = true, Location = GeoPoints.Create(23.7 + km / 111.195, 90.4) }
        };
        return new CartLine(new CartItem { ProductId = product.Id, Quantity = quantity }, product, SaleRules.Price(product, quantity, null));
    }

    private static CheckoutQuoteModel Quote(IReadOnlyList<CartLine> lines) => CheckoutCalculator.Quote(lines, new ResolvedTarget("C", "01700000000", new PostalAddress(), 23.7, 90.4),
        new DeliveryPlanner(new DeliveryChargeCalculator(DeliveryChargeCalculator.DefaultRules()), new PlatformSettingsSnapshot()), DateTimeOffset.UtcNow).Quote;

    private static readonly Guid Near = Guid.Parse("00000000-0000-0000-0000-000000000001"), AlsoNear = Guid.Parse("00000000-0000-0000-0000-000000000002"), Far = Guid.Parse("00000000-0000-0000-0000-000000000003");

    /// <summary>Two shops 0.5 km apart and one 8 km away: two deliveries.</summary>
    private static readonly CartLine[] Cart = { Line(Near, 1, 333.33m), Line(AlsoNear, 1.5, 100.10m), Line(Far, 9, 250.55m) };

    private static CouponCheck Check(Coupon coupon, CheckoutQuoteModel quote) => CouponRules.Check(coupon, Cart.Select(l => new CouponLine(l.Product.Id, l.Product.ShopId, l.Price.Total)).ToList(),
        quote.DeliveryCharge, 0, 0, false, false, DateTimeOffset.UtcNow, false);

    private static Coupon Coupon(CouponKind kind, decimal value, Guid? shop = null) => new()
    {
        Code = "X", Kind = kind, Value = value, ShopId = shop, PaidBy = shop is null ? CouponPayer.Platform : CouponPayer.Shop, StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(1)
    };

    private static CheckoutQuoteModel Divided(Coupon? coupon, decimal wallet, decimal slotPercent = 0)
    {
        var quote = Quote(Cart);
        if (slotPercent > 0) SlotRules.Apply(quote, new ChosenSlot(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(2), DateTimeOffset.UtcNow), null, slotPercent);
        var check = coupon is null ? null : Check(coupon, quote);
        quote.CouponDiscount = check?.Amount ?? 0;
        quote.Total -= quote.CouponDiscount;
        quote.WalletPart = Math.Min(wallet, quote.Total);
        quote.AmountDue = quote.Total - quote.WalletPart;
        CheckoutCalculator.Divide(quote, Cart, check);

        Assert.Equal((quote.Subtotal, quote.DiscountTotal, quote.DeliveryCharge, quote.CouponDiscount, quote.Total, quote.WalletPart, quote.AmountDue, quote.SlotSaving),
            (quote.Deliveries.Sum(d => d.Subtotal), quote.Deliveries.Sum(d => d.DiscountTotal), quote.Deliveries.Sum(d => d.Charge), quote.Deliveries.Sum(d => d.CouponDiscount),
                quote.Deliveries.Sum(d => d.Total), quote.Deliveries.Sum(d => d.WalletPart), quote.Deliveries.Sum(d => d.AmountDue), quote.Deliveries.Sum(d => d.SlotSaving)));
        Assert.All(quote.Deliveries, d => Assert.Equal(d.Total, d.Subtotal - d.DiscountTotal - d.CouponDiscount + d.Charge));
        Assert.All(quote.Deliveries, d => Assert.Equal(d.Charge, d.DistanceCharge + d.FurtherShopsCharge + d.SizeCharge - d.SlotSaving));
        Assert.All(quote.Deliveries, d => Assert.True(d.AmountDue >= 0 && d.WalletPart >= 0 && d.CouponDiscount >= 0));
        return quote;
    }

    [Fact]
    public void Two_deliveries_with_their_own_amounts()
    {
        var quote = Divided(null, 0);
        Assert.Equal(2, quote.Deliveries.Count);
        Assert.Equal((1, 433.43m, 60m, 493.43m), (quote.Deliveries[0].PartNumber, quote.Deliveries[0].Subtotal, quote.Deliveries[0].Charge, quote.Deliveries[0].Total));
        Assert.Equal((2, 250.55m, 100m, 350.55m), (quote.Deliveries[1].PartNumber, quote.Deliveries[1].Subtotal, quote.Deliveries[1].Charge, quote.Deliveries[1].Total));
        Assert.Equal((40m, 0m), (quote.Deliveries[0].TogetherSaving, quote.Deliveries[1].TogetherSaving));
        Assert.Equal(new[] { 0m, 10m }, quote.Deliveries[0].Shops.Select(s => s.ExtraCharge));
        Assert.Equal((DeliverySplitReason.TooFar, 8.0), (quote.Deliveries[1].SplitReason!.Value, quote.Deliveries[1].ApartKm!.Value));
    }

    [Fact]
    public void A_shops_coupon_belongs_to_the_order_with_that_shop()
    {
        var quote = Divided(Coupon(CouponKind.Percent, 10, Far), 77.77m);
        Assert.Equal((0m, 25.06m), (quote.Deliveries[0].CouponDiscount, quote.Deliveries[1].CouponDiscount));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100.01, 0)]
    [InlineData(777.77, 20)]
    [InlineData(5000, 33)]
    public void A_platform_coupon_and_the_wallet_are_divided_exactly(decimal wallet, decimal slotPercent)
    {
        Divided(Coupon(CouponKind.Percent, 7), wallet, slotPercent);
        Divided(Coupon(CouponKind.Amount, 99.99m), wallet, slotPercent);
        Divided(null, wallet, slotPercent);
        var free = Divided(Coupon(CouponKind.FreeDelivery, 0), wallet, slotPercent);
        Assert.All(free.Deliveries, d => Assert.Equal(d.Charge, d.CouponDiscount));
        var capped = Coupon(CouponKind.FreeDelivery, 0);
        capped.MaxDiscount = 55;
        Assert.Equal(55m, Divided(capped, wallet, slotPercent).CouponDiscount);
    }

    private sealed class Ledger(decimal balance) : IWalletLedger
    {
        public Wallet Wallet { get; } = new() { Balance = balance };
        public List<(Guid? Order, decimal Change)> Posted { get; } = new();
        public Task<Wallet> GetOrCreateAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken) => Task.FromResult(Wallet);
        public Task<Wallet> GetPlatformWalletAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task LockAsync(Guid walletId, CancellationToken cancellationToken) => Task.CompletedTask;
        public WalletTransaction Post(Wallet wallet, WalletTransactionType type, decimal balanceChange, decimal cashInHandChange, string referenceType, Guid referenceId, string? description, string? createdBy, string? part = null)
        {
            wallet.Balance += balanceChange;
            Posted.Add((referenceId, balanceChange));
            return new WalletTransaction();
        }
    }

    private static Order[] Orders(PaymentMethod method, params decimal[] totals) => totals.Select(t => new Order { Id = Guid.NewGuid(), Total = t, PaymentMethod = method }).ToArray();

    [Theory]
    [InlineData(PaymentMethod.CashOnDelivery)]
    [InlineData(PaymentMethod.Card)]
    public async Task The_wallet_pays_a_part_of_every_order(PaymentMethod method)
    {
        var (ledger, orders) = (new Ledger(100), Orders(method, 493.43m, 350.55m, 0));
        await WalletPayments.TakeAsync(ledger, orders, null, default);
        Assert.Equal((58.46m, 41.54m, 0m), (orders[0].WalletPaid, orders[1].WalletPaid, orders[2].WalletPaid));
        Assert.Equal((0m, 2), (ledger.Wallet.Balance, ledger.Posted.Count)); // nothing is posted for an order without a part
        Assert.Equal((method, PaymentStatus.Unpaid), (orders[0].PaymentMethod, orders[0].PaymentStatus));
        // While the card payment is open an order without an amount waits with the others.
        Assert.Equal(method == PaymentMethod.Card ? PaymentMethod.Card : PaymentMethod.Wallet, orders[2].PaymentMethod);
    }

    [Fact]
    public async Task A_wallet_that_pays_everything_pays_every_order()
    {
        var (ledger, orders) = (new Ledger(1000), Orders(PaymentMethod.Card, 493.43m, 350.55m, 0));
        await WalletPayments.TakeAsync(ledger, orders, null, default);
        Assert.All(orders, o => Assert.Equal((PaymentMethod.Wallet, PaymentStatus.Paid, 0m), (o.PaymentMethod, o.PaymentStatus, o.AmountDue)));
        Assert.Equal(156.02m, ledger.Wallet.Balance);
    }

    [Fact]
    public void The_order_mail_says_which_part_it_is()
    {
        string Mail(string locale, int parts) => OrderEmails.Render(locale, "Rina", "Order placed", "Thanks", new OrderEmailSummary(Guid.NewGuid(), Guid.NewGuid(), "OO-1", DateTimeOffset.UtcNow,
            PaymentMethod.Card, PaymentStatus.Paid, "Rina", "01700000000", "Road 1", 100, 0, 50, 0, null, 150, 0, null, Array.Empty<OrderEmailShop>(), 2, parts), null).HtmlBody;
        Assert.Contains("Part 2 of 3", Mail("en", 3));
        Assert.Contains(System.Net.WebUtility.HtmlEncode("৩টির মধ্যে ২ নম্বর"), Mail("bn", 3));
        Assert.DoesNotContain("Part 2", Mail("en", 1));
    }

    [Theory]
    [InlineData(DeliveryChargeRuleType.ExtraStop, null, false)]
    [InlineData(DeliveryChargeRuleType.ExtraStop, 2.5, true)]
    [InlineData(DeliveryChargeRuleType.Distance, null, true)]
    public void A_step_for_a_further_shop_needs_a_distance(DeliveryChargeRuleType type, double? upTo, bool valid) =>
        Assert.Equal(valid, new UpsertDeliveryChargeRuleCommandValidator().Validate(new UpsertDeliveryChargeRuleCommand { RuleType = type, UpToValue = (decimal?)upTo, Charge = 10 }).IsValid);
}

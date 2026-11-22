using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.Services;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;

namespace OrganicOption.UnitTests;

public class EnumCatalogueTests
{
    [Theory]
    [InlineData(OrderStatus.PendingPayment, "pending_payment")]
    [InlineData(PaymentMethod.CashOnDelivery, "cash_on_delivery")]
    [InlineData(PayoutMethod.Bkash, "bkash")]
    [InlineData(PaymentProvider.SslCommerz, "ssl_commerz")]
    [InlineData(ShopOrderStatus.ReadyForPickup, "ready_for_pickup")]
    public void Database_and_json_value_is_snake_case(Enum value, string expected)
    {
        var member = EnumCatalogue.Members(value.GetType()).Single(m => Equals(m.EnumValue, value));
        Assert.Equal(expected, member.Value);
    }

    [Fact]
    public void Options_are_localized() =>
        Assert.Equal("ক্যাশ অন ডেলিভারি", EnumCatalogue.Options(typeof(PaymentMethod), "bn").First().Label);

    [Fact]
    public void Flags_none_member_is_not_offered() =>
        Assert.DoesNotContain(EnumCatalogue.Members(typeof(ProductCampaigns)), m => m.Value == "none");

    [Fact]
    public void Every_option_set_member_has_a_bangla_label()
    {
        var missing = typeof(OrderStatus).Assembly.GetTypes()
            .Where(t => t.IsEnum && t.IsDefined(typeof(OptionSetAttribute), false))
            .SelectMany(t => EnumCatalogue.Members(t).Where(m => m.LabelBn == m.LabelEn && m.LabelBn.All(c => c < 128)).Select(m => $"{t.Name}.{m.Value}"))
            .ToList();
        Assert.Empty(missing);
    }
}

public class OrderRuleTests
{
    [Theory]
    [InlineData(OrderStatus.PendingPayment, false, true)]
    [InlineData(OrderStatus.Placed, false, true)]
    [InlineData(OrderStatus.RiderAssigned, false, true)]
    [InlineData(OrderStatus.RiderAssigned, true, false)]
    [InlineData(OrderStatus.OnDelivery, false, false)]
    [InlineData(OrderStatus.Delivered, false, false)]
    public void Customer_cancellation_follows_BR02(OrderStatus status, bool anyReleased, bool expected) =>
        Assert.Equal(expected, OrderRules.CanCustomerCancel(status, anyReleased));

    [Theory]
    [InlineData(100, 0, 100)]
    [InlineData(100, 10, 90)]
    [InlineData(33.33, 15, 28.33)]
    public void Effective_price_rounds_half_up(decimal price, decimal discount, decimal expected) =>
        Assert.Equal(expected, new Product { UnitPrice = price, DiscountPercent = discount }.EffectiveUnitPrice);

    [Fact]
    public void Commission_and_rider_share_use_settings()
    {
        var settings = new OrganicOption.Common.Settings.PlatformSettingsSnapshot { CommissionFarmerPercent = 5, CommissionRiderSharePercent = 80 };
        Assert.Equal(25m, OrderMath.Commission(500m, settings));
        Assert.Equal(120m, OrderMath.RiderEarning(150m, settings));
    }

    [Fact]
    public void Default_settings_keep_legacy_economics()
    {
        var settings = new OrganicOption.Common.Settings.PlatformSettingsSnapshot();
        Assert.Equal(0m, OrderMath.Commission(500m, settings));
        Assert.Equal(150m, OrderMath.RiderEarning(150m, settings));
    }
}

public class NotificationTextTests
{
    [Fact]
    public void Renders_english_and_bangla()
    {
        var (titleEn, bodyEn) = NotificationTexts.Render(NotificationType.OrderPlaced, "en", new object?[] { "OO-261122-000001" });
        var (titleBn, bodyBn) = NotificationTexts.Render(NotificationType.OrderPlaced, "bn", new object?[] { "OO-261122-000001" });
        Assert.Equal("Order placed", titleEn);
        Assert.Contains("OO-261122-000001", bodyEn);
        Assert.Equal("অর্ডার সম্পন্ন", titleBn);
        Assert.Contains("OO-261122-000001", bodyBn);
    }

    [Fact]
    public void Locale_normalization()
    {
        Assert.Equal("bn", Locales.Normalize("bn-BD"));
        Assert.Equal("en", Locales.Normalize("fr"));
        Assert.Equal("en", Locales.Normalize(null));
    }
}

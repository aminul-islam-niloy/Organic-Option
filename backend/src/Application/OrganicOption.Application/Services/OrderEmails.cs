using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Application.Common;

namespace OrganicOption.Application.Services;

/// <summary>What an order e-mail shows: the order, its shops and items, totals and the delivery address.</summary>
public sealed record OrderEmailSummary(
    Guid OrderId,
    Guid CustomerId,
    string OrderNo,
    DateTimeOffset PlacedAt,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    string RecipientName,
    string RecipientPhone,
    string Address,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal DeliveryCharge,
    decimal CouponDiscount,
    string? CouponCode,
    decimal Total,
    decimal WalletPaid,
    string? CancelReason,
    IReadOnlyList<OrderEmailShop> Shops,
    int PartNumber = 1,
    int PartCount = 1);

public sealed record OrderEmailShop(string ShopName, IReadOnlyList<OrderEmailItem> Items);

public sealed record OrderEmailItem(string Name, decimal Quantity, ProductUnit Unit, decimal UnitPrice, decimal DiscountPercent, decimal LineTotal);

public static class OrderEmails
{
    /// <summary>Order notifications that get the full order e-mail (when they go to the order's customer).</summary>
    public static readonly HashSet<NotificationType> Types = new()
    {
        NotificationType.OrderPlaced, NotificationType.PaymentSucceeded, NotificationType.OrderDelivered, NotificationType.OrderCancelled, NotificationType.OrderNotAccepted,
        NotificationType.PaymentRejected
    };

    /// <summary>Loads the summaries of the given orders in one query.</summary>
    public static async Task<Dictionary<Guid, OrderEmailSummary>> LoadAsync(ICoreDbContext context, IReadOnlyCollection<Guid> orderIds,
        CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0) return new Dictionary<Guid, OrderEmailSummary>();
        var orders = await context.Orders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new
            {
                o.Id, o.CustomerId, o.OrderNo, o.PlacedAt, o.PaymentMethod, o.PaymentStatus, o.RecipientName, o.RecipientPhone,
                o.DeliveryAddress, o.Subtotal, o.DiscountTotal, o.DeliveryCharge, o.CouponDiscount, o.CouponCode, o.Total, o.WalletPaid, o.CancelReason, o.PartNumber, o.PartCount,
                Shops = o.ShopOrders.Select(s => new
                {
                    ShopName = s.Shop!.Name,
                    Items = s.Items.Select(i => new OrderEmailItem(i.ProductName, i.Quantity, i.Unit, i.UnitPrice, i.DiscountPercent, i.LineTotal)).ToList()
                }).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return orders.ToDictionary(o => o.Id, o => new OrderEmailSummary(
            o.Id, o.CustomerId, o.OrderNo, o.PlacedAt, o.PaymentMethod, o.PaymentStatus, o.RecipientName, o.RecipientPhone,
            o.DeliveryAddress.ToString(), o.Subtotal, o.DiscountTotal, o.DeliveryCharge, o.CouponDiscount, o.CouponCode, o.Total, o.WalletPaid, o.CancelReason,
            o.Shops.Select(s => new OrderEmailShop(s.ShopName, s.Items)).ToList(), o.PartNumber, o.PartCount));
    }

    /// <summary>The order e-mail in the customer's language: headline, items per shop, totals, payment, address, a link.</summary>
    public static EmailMessage Render(string locale, string firstName, string title, string message, OrderEmailSummary order, string? link)
    {
        var bn = locale == "bn";
        static string E(string s) => WebUtility.HtmlEncode(s);
        string T(string en, string bangla) => bn ? bangla : en;
        string Money(decimal amount) => "৳" + Digits(amount.ToString("#,##0.##", CultureInfo.InvariantCulture), bn);
        string Qty(decimal q) => Digits(q.ToString("0.###", CultureInfo.InvariantCulture), bn);

        var html = new StringBuilder()
            .Append("<div style=\"background:#f3f7f3;padding:24px 12px;font-family:'Hind Siliguri','Noto Sans Bengali',Arial,sans-serif;color:#1f2d1f\">")
            .Append("<div style=\"max-width:600px;margin:auto;background:#fff;border:1px solid #dbe5db;border-radius:14px;overflow:hidden\">")
            .Append("<div style=\"background:#2e7d32;color:#fff;padding:18px 24px\">")
            .Append("<div style=\"font-size:20px;font-weight:700\">Organic Option</div>")
            .Append($"<div style=\"font-size:13px;opacity:.9\">{E(T("Fresh from the farm to your door", "খামার থেকে সরাসরি আপনার দোরগোড়ায়"))}</div></div>")
            .Append("<div style=\"padding:22px 24px\">")
            .Append($"<h2 style=\"margin:0 0 6px;color:#1b5e20;font-size:20px\">{E(title)}</h2>")
            .Append($"<p style=\"margin:0 0 4px\">{E(bn ? $"প্রিয় {firstName}," : $"Dear {firstName},")}</p>")
            .Append($"<p style=\"margin:0 0 14px\">{E(message)}</p>");
        if (!string.IsNullOrWhiteSpace(order.CancelReason))
            html.Append($"<p style=\"margin:0 0 14px;color:#b71c1c\">{E(T("Reason", "কারণ"))}: {E(order.CancelReason!)}</p>");

        html.Append("<table role=\"presentation\" style=\"width:100%;border-collapse:collapse;font-size:14px;margin-bottom:14px\">")
            .Append($"<tr><td style=\"color:#5f6b5f\">{E(T("Order", "অর্ডার"))}</td><td style=\"text-align:right;font-weight:700\">{E(order.OrderNo)}</td></tr>")
            .Append(order.PartCount == 1 ? string.Empty // BR-99: the other goods come with an order (and an e-mail) of their own
                : $"<tr><td style=\"color:#5f6b5f\">{E(T("Delivery", "ডেলিভারি"))}</td><td style=\"text-align:right\">{E(T($"Part {order.PartNumber} of {order.PartCount}", $"{Digits(order.PartCount.ToString(CultureInfo.InvariantCulture), bn)}টির মধ্যে {Digits(order.PartNumber.ToString(CultureInfo.InvariantCulture), bn)} নম্বর"))}</td></tr>")
            .Append($"<tr><td style=\"color:#5f6b5f\">{E(T("Placed", "অর্ডারের সময়"))}</td><td style=\"text-align:right\">{E(BangladeshTime.Format(order.PlacedAt, bn))}</td></tr>")
            .Append($"<tr><td style=\"color:#5f6b5f\">{E(T("Payment", "পেমেন্ট"))}</td><td style=\"text-align:right\">{E(EnumCatalogue.Label(order.PaymentMethod, locale))} · {E(EnumCatalogue.Label(order.PaymentStatus, locale))}</td></tr>")
            .Append("</table>");

        foreach (var shop in order.Shops)
        {
            html.Append($"<div style=\"margin:14px 0 6px;font-weight:700;color:#2e7d32\">{E(shop.ShopName)}</div>")
                .Append("<table role=\"presentation\" style=\"width:100%;border-collapse:collapse;font-size:14px\">");
            foreach (var item in shop.Items)
            {
                var unit = EnumCatalogue.Label(item.Unit, locale);
                var discount = item.DiscountPercent > 0 ? $" <span style=\"color:#e65100\">−{Digits(item.DiscountPercent.ToString("0.##", CultureInfo.InvariantCulture), bn)}%</span>" : string.Empty;
                html.Append("<tr style=\"border-top:1px solid #eef2ee\">")
                    .Append($"<td style=\"padding:8px 0\">{E(item.Name)}<div style=\"color:#5f6b5f;font-size:12px\">{E(Qty(item.Quantity))} {E(unit)} × {E(Money(item.UnitPrice))}{discount}</div></td>")
                    .Append($"<td style=\"padding:8px 0;text-align:right;white-space:nowrap\">{E(Money(item.LineTotal))}</td></tr>");
            }
            html.Append("</table>");
        }

        void Line(string label, string value, bool strong = false) => html.Append(
            $"<tr><td style=\"padding:3px 0;{(strong ? "font-weight:700;font-size:16px" : "color:#5f6b5f")}\">{E(label)}</td>" +
            $"<td style=\"padding:3px 0;text-align:right;{(strong ? "font-weight:700;font-size:16px;color:#1b5e20" : "")}\">{E(value)}</td></tr>");
        html.Append("<table role=\"presentation\" style=\"width:100%;border-collapse:collapse;font-size:14px;margin-top:12px;border-top:2px solid #dbe5db\">");
        Line(T("Subtotal", "উপমোট"), Money(order.Subtotal));
        if (order.DiscountTotal > 0) Line(T("Discount", "ছাড়"), "−" + Money(order.DiscountTotal));
        Line(T("Delivery", "ডেলিভারি চার্জ"), order.DeliveryCharge == 0 ? T("Free", "ফ্রি") : Money(order.DeliveryCharge));
        if (order.CouponDiscount > 0) Line(T("Coupon", "কুপন") + $" {order.CouponCode}", "−" + Money(order.CouponDiscount));
        Line(T("Total", "সর্বমোট"), Money(order.Total), strong: true);
        if (order.WalletPaid > 0)
        {
            Line(T("Paid from the wallet", "ওয়ালেট থেকে দেওয়া"), "−" + Money(order.WalletPaid));
            Line(T("Left to pay", "বাকি দিতে হবে"), Money(order.Total - order.WalletPaid));
        }
        html.Append("</table>");

        html.Append("<div style=\"margin-top:16px;padding:12px 14px;background:#f6faf6;border-radius:10px;font-size:14px\">")
            .Append($"<div style=\"font-weight:700;margin-bottom:4px\">{E(T("Delivery to", "ডেলিভারি ঠিকানা"))}</div>")
            .Append($"<div>{E(order.RecipientName)} · {E(Digits(order.RecipientPhone, bn))}</div>")
            .Append($"<div style=\"color:#5f6b5f\">{E(order.Address)}</div></div>");

        if (link is not null)
            html.Append("<div style=\"text-align:center;margin:22px 0 6px\">")
                .Append($"<a href=\"{E(link)}\" style=\"display:inline-block;background:#2e7d32;color:#fff;padding:12px 26px;border-radius:8px;text-decoration:none;font-weight:700\">{E(T("View your order", "অর্ডার দেখুন"))}</a></div>");

        html.Append("</div>")
            .Append($"<div style=\"padding:14px 24px;background:#f6faf6;color:#5f6b5f;font-size:12px;text-align:center\">{E(T("Questions? Reply to this e-mail or open Help in the app.", "কোনো প্রশ্ন? এই ইমেইলের উত্তর দিন অথবা অ্যাপের সাহায্য অংশে যান।"))}</div>")
            .Append("</div></div>");

        var text = new StringBuilder()
            .AppendLine(bn ? $"প্রিয় {firstName}," : $"Dear {firstName},").AppendLine().AppendLine(message).AppendLine()
            .AppendLine($"{T("Order", "অর্ডার")}: {order.OrderNo}");
        foreach (var item in order.Shops.SelectMany(s => s.Items))
            text.AppendLine($"- {item.Name}: {Qty(item.Quantity)} {EnumCatalogue.Label(item.Unit, locale)} = {Money(item.LineTotal)}");
        text.AppendLine($"{T("Total", "সর্বমোট")}: {Money(order.Total)}");
        if (order.WalletPaid > 0) text.AppendLine($"{T("Paid from the wallet", "ওয়ালেট থেকে দেওয়া")}: {Money(order.WalletPaid)}, {T("left to pay", "বাকি দিতে হবে")}: {Money(order.Total - order.WalletPaid)}");
        if (link is not null) text.AppendLine().AppendLine(link);

        return new EmailMessage(string.Empty, $"{title} — {order.OrderNo}", html.ToString(), text.ToString());
    }

    private static string Digits(string value, bool bangla) => !bangla ? value
        : string.Concat(value.Select(c => c is >= '0' and <= '9' ? (char)('০' + (c - '0')) : c));
}

using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.SaleLogic;

/// <summary>
/// Worker job (BR-88): only tells people. Sales start, end and sell out without it. Customers who saved a product hear
/// once when its sale starts, the farmer once when it is over or sold out, the shops once when they can join a campaign.
/// </summary>
public class RunSaleUpkeepCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RunSaleUpkeepCommand, int>
    {
        private const int Batch = 200;
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<int> Handle(RunSaleUpkeepCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var messages = new List<NotificationRequest>();
            var done = await StartedAsync(messages, now, cancellationToken) + await EndedAsync(messages, now, cancellationToken) + await CampaignsAsync(messages, now, cancellationToken);
            if (done == 0) return 0;
            if (messages.Count > 0) await _notifications.QueueAsync(messages, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            if (messages.Count > 0) await _notifications.DispatchPendingAsync(cancellationToken);
            return done;
        }

        private async Task<int> StartedAsync(List<NotificationRequest> messages, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var started = await context.ProductSales.Include(s => s.Product).Running(now).Where(s => s.StartAnnouncedAt == null)
                .OrderBy(s => s.StartsAt).ThenBy(s => s.Id).Take(Batch).ToListAsync(cancellationToken);
            if (started.Count == 0) return 0;
            foreach (var sale in started) sale.StartAnnouncedAt = now;

            var onSale = started.Where(s => s.Product is { Status: ProductStatus.Active, IsAvailable: true, StockQuantity: > 0 }).ToDictionary(s => s.ProductId);
            var ids = onSale.Keys.ToList();
            var saved = await context.FavoriteProducts.AsNoTracking().OfPublicShops().Where(f => ids.Contains(f.ProductId)).OrderBy(f => f.Id).Take(5000)
                .Select(f => new { f.UserId, f.ProductId }).ToListAsync(cancellationToken);
            // One message per customer, about the best price, also when a campaign starts with many saved products.
            messages.AddRange(saved.GroupBy(f => f.UserId).Select(g =>
            {
                var best = g.Select(f => onSale[f.ProductId]).OrderBy(s => s.SalePrice / Math.Max(0.01m, s.Product!.UnitPrice)).ThenBy(s => s.Id).First();
                return new NotificationRequest(g.Key, NotificationType.SaleStarted, new object?[] { best.Product!.Name, best.SalePrice, best.EndsAt },
                    $"/products/{best.ProductId}", nameof(Product), best.ProductId);
            }));
            return started.Count;
        }

        private async Task<int> EndedAsync(List<NotificationRequest> messages, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var ended = await context.ProductSales.Where(s => s.IsActive && s.EndAnnouncedAt == null && s.StartsAt <= now)
                .Select(s => new
                {
                    Sale = s, s.Product!.Name, s.Shop!.OwnerUserId,
                    Sold = context.OrderItems.Where(i => i.SaleId == s.Id && i.ShopOrder!.Status != ShopOrderStatus.Cancelled).Sum(i => (decimal?)i.SaleQuantity) ?? 0
                })
                .Where(s => s.Sale.EndsAt <= now || s.Sold >= s.Sale.QuantityLimit)
                .OrderBy(s => s.Sale.EndsAt).ThenBy(s => s.Sale.Id).Take(Batch).ToListAsync(cancellationToken);
            foreach (var row in ended)
            {
                row.Sale.EndAnnouncedAt = now;
                messages.Add(new NotificationRequest(row.OwnerUserId, NotificationType.SaleEnded, new object?[] { row.Name, row.Sold }, $"/sales?id={row.Sale.Id}", nameof(ProductSale), row.Sale.Id));
            }
            return ended.Count;
        }

        private async Task<int> CampaignsAsync(List<NotificationRequest> messages, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var campaigns = await context.SaleCampaigns.Where(c => c.IsActive && c.AnnouncedAt == null && c.JoinUntil > now).OrderBy(c => c.StartsAt).Take(5).ToListAsync(cancellationToken);
            if (campaigns.Count == 0) return 0;
            var owners = await context.Shops.AsNoTracking().Where(s => s.Status == ShopStatus.Active).Select(s => new { s.OwnerUserId, s.Owner!.Locale }).Distinct().ToListAsync(cancellationToken);
            foreach (var campaign in campaigns)
            {
                campaign.AnnouncedAt = now;
                messages.AddRange(owners.Select(o => new NotificationRequest(o.OwnerUserId, NotificationType.SaleCampaignOpen,
                    new object?[] { o.Locale == "bn" ? campaign.TitleBn ?? campaign.Title : campaign.Title, campaign.JoinUntil }, "/sales", nameof(SaleCampaign), campaign.Id)));
            }
            return campaigns.Count;
        }
    }
}

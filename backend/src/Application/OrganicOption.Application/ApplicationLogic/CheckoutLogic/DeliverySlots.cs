using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.CheckoutLogic;

/// <summary>BR-91: a time slot on a day (Bangladesh day).</summary>
public class DeliverySlotChoice
{
    public Guid SlotId { get; set; }
    public DateOnly Day { get; set; }
}

public class DeliverySlotOptionModel
{
    public Guid SlotId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    /// <summary>False: full, or too late to choose.</summary>
    public bool IsAvailable { get; set; }
    public bool IsFull { get; set; }
}

public class DeliverySlotDayModel
{
    public DateOnly Day { get; set; }
    public IReadOnlyList<DeliverySlotOptionModel> Slots { get; set; } = Array.Empty<DeliverySlotOptionModel>();
}

public class DeliverySlotsModel
{
    /// <summary>False when the cart has a pre-order product: then a time on or after <see cref="PreOrderDay"/> is needed.</summary>
    public bool AsSoonAsPossible { get; set; }
    public DateOnly? PreOrderDay { get; set; }
    /// <summary>What choosing a time takes off the delivery charge.</summary>
    public decimal DiscountPercent { get; set; }
    /// <summary>Only days with at least one time that can still be chosen; empty = no times are offered.</summary>
    public IReadOnlyList<DeliverySlotDayModel> Days { get; set; } = Array.Empty<DeliverySlotDayModel>();
}

internal sealed record ChosenSlot(DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset DispatchFrom);

internal static class SlotRules
{
    public static (DateTimeOffset Start, DateTimeOffset End) Times(DeliverySlot slot, DateOnly day)
    {
        var midnight = BangladeshTime.StartOf(day);
        return (midnight + slot.StartTime.ToTimeSpan(), midnight + slot.EndTime.ToTimeSpan());
    }

    /// <summary>The day on which every pre-order product is ready; null when all goods are ready now.</summary>
    public static DateOnly? PreOrderDay(IEnumerable<Product> products, DateOnly today) =>
        products.Where(p => p.AvailableFrom > today).Max(p => p.AvailableFrom);

    /// <summary>First and last day that can be chosen.</summary>
    public static (DateOnly First, DateOnly Last) Days(DateOnly? preOrderDay, DateOnly today, int daysAhead)
    {
        var first = preOrderDay ?? today;
        return (first, first.AddDays(daysAhead));
    }

    public static bool InTime(DateTimeOffset start, DateTimeOffset now, int leadMinutes) => start >= now.AddMinutes(leadMinutes);

    /// <summary>Orders that take a place in the slots starting in this period.</summary>
    public static IQueryable<Order> Taken(ICoreDbContext context) => context.Orders.Where(o => o.SlotStart != null && o.Status != OrderStatus.Cancelled);

    /// <summary>
    /// The chosen time, or why it cannot be used (in the customer's language). Without a choice: fine, unless a product is only
    /// for pre-order.
    /// </summary>
    /// <param name="lockIt">When placing the order: two customers cannot take the last place.</param>
    /// <param name="extraLeadMinutes">BR-105: a list the shops still have to answer needs more time.</param>
    /// <param name="orders">BR-99: orders this checkout makes; every one of them takes a place.</param>
    public static async Task<(ChosenSlot? Slot, string? Problem)> ResolveAsync(ICoreDbContext context, DeliverySlotChoice? choice, IReadOnlyList<CartLine> lines,
        PlatformSettingsSnapshot settings, DateTimeOffset now, bool lockIt, bool bangla, CancellationToken cancellationToken, int extraLeadMinutes = 0, int orders = 1)
    {
        var today = BangladeshTime.DayOf(now);
        var preOrderDay = PreOrderDay(lines.Select(l => l.Product), today);
        string Day(DateOnly day) => BangladeshTime.Day(day.ToDateTime(TimeOnly.MinValue), bangla);
        if (choice is null)
            return (null, preOrderDay is not { } ready ? null : bangla
                ? $"কার্টে প্রি-অর্ডারের পণ্য আছে। {Day(ready)} বা তার পরের একটি ডেলিভারির সময় বেছে নিন।"
                : $"Your cart has a pre-order product. Choose a delivery time on or after {Day(ready)}.");

        if (lockIt) await context.Database.ExecuteSqlAsync($"SELECT 1 FROM delivery.\"DeliverySlots\" WHERE \"Id\" = {choice.SlotId} FOR UPDATE", cancellationToken);
        var slot = await context.DeliverySlots.AsNoTracking().FirstOrDefaultAsync(s => s.Id == choice.SlotId && s.IsActive, cancellationToken);
        var (first, last) = Days(preOrderDay, today, settings.SlotDaysAhead);
        if (slot is null || choice.Day < today || choice.Day > last)
            return (null, bangla ? "এই সময়টি আর নেই। অন্য সময় বেছে নিন।" : "This time is no longer offered. Please choose another one.");
        if (choice.Day < first)
            return (null, bangla ? $"কার্টের একটি পণ্য {Day(first)} তারিখে তৈরি হবে। তার পরের সময় বেছে নিন।" : $"A product in your cart is ready on {Day(first)}. Choose a time from that day on.");

        var (start, end) = Times(slot, choice.Day);
        if (!InTime(start, now, settings.SlotLeadMinutes + extraLeadMinutes))
            return (null, bangla ? "এই সময়ের জন্য দেরি হয়ে গেছে। পরের একটি সময় বেছে নিন।" : "It is too late for this time. Please choose a later one.");
        if (slot.MaxOrders is { } max && await Taken(context).CountAsync(o => o.SlotStart == start && o.SlotEnd == end, cancellationToken) + orders > max)
            return (null, bangla ? "এই সময়ে আর জায়গা নেই। অন্য সময় বেছে নিন।" : "This time is full. Please choose another one.");
        if (lines.FirstOrDefault(l => l.Product.ExpiresAt < end) is { } old)
            return (null, bangla ? $"{old.Product.Name} এই সময়ের আগেই মেয়াদ শেষ হবে। আগের কোনো সময় বেছে নিন।" : $"{old.Product.Name} expires before this time. Choose an earlier one.");
        return (new ChosenSlot(start, end, start.AddMinutes(-settings.SlotDispatchMinutes)), null);
    }

    /// <summary>BR-105: an offer is taken for a time that was chosen earlier. Locks it; refuses when it is full by now.</summary>
    public static async Task EnsurePlaceAsync(ICoreDbContext context, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var (from, to) = (TimeOf(start), TimeOf(end));
        await context.Database.ExecuteSqlAsync($"SELECT 1 FROM delivery.\"DeliverySlots\" WHERE \"StartTime\" = {from} AND \"EndTime\" = {to} FOR UPDATE", cancellationToken);
        var max = await context.DeliverySlots.AsNoTracking().Where(s => s.StartTime == from && s.EndTime == to).Select(s => s.MaxOrders).FirstOrDefaultAsync(cancellationToken);
        if (max is { } most && await Taken(context).CountAsync(o => o.SlotStart == start && o.SlotEnd == end, cancellationToken) >= most)
            throw new ConflictException(ErrorMessages.OrderRequestTimeFull);
    }

    public static TimeOnly TimeOf(DateTimeOffset at) => TimeOnly.FromDateTime(at.ToOffset(BangladeshTime.Offset).DateTime);

    public static decimal Saving(decimal deliveryCharge, decimal discountPercent) => Money.Round(deliveryCharge * discountPercent / 100m);

    /// <summary>The times of these days with what is still free; only days with at least one time that can be chosen.</summary>
    /// <param name="goodsLast">Whether the goods are still good at the end of the time.</param>
    public static async Task<IReadOnlyList<DeliverySlotDayModel>> DaysAsync(ICoreDbContext context, DateOnly first, DateOnly last, DateTimeOffset now, int leadMinutes,
        Func<DateTimeOffset, bool> goodsLast, CancellationToken cancellationToken)
    {
        var slots = await context.DeliverySlots.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.StartTime).ThenBy(s => s.EndTime).ToListAsync(cancellationToken);
        var (from, to) = (BangladeshTime.StartOf(first), BangladeshTime.StartOf(last.AddDays(1)));
        var taken = await Taken(context).Where(o => o.SlotStart >= from && o.SlotStart < to)
            .GroupBy(o => new { o.SlotStart, o.SlotEnd }).Select(g => new { g.Key.SlotStart, g.Key.SlotEnd, Count = g.Count() }).ToListAsync(cancellationToken);

        var days = new List<DeliverySlotDayModel>();
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            var options = slots.Select(slot =>
            {
                var (start, end) = Times(slot, day);
                var full = slot.MaxOrders <= (taken.FirstOrDefault(t => t.SlotStart == start && t.SlotEnd == end)?.Count ?? 0);
                return new DeliverySlotOptionModel
                {
                    SlotId = slot.Id, StartsAt = start, EndsAt = end, IsFull = full, IsAvailable = !full && InTime(start, now, leadMinutes) && goodsLast(end)
                };
            }).ToList();
            if (options.Any(o => o.IsAvailable)) days.Add(new DeliverySlotDayModel { Day = day, Slots = options });
        }
        return days;
    }

    /// <summary>Puts the time and its saving on the quote; run it before the coupon, so free delivery gives what is really charged.</summary>
    public static void Apply(CheckoutQuoteModel quote, ChosenSlot? slot, string? problem, decimal discountPercent)
    {
        quote.SlotProblem = problem;
        if (slot is null) return;
        quote.SlotStart = slot.StartsAt;
        quote.SlotEnd = slot.EndsAt;
        foreach (var shop in quote.Shops)
        {
            var saving = Saving(shop.DeliveryCharge, discountPercent);
            shop.DeliveryCharge -= saving;
            quote.SlotSaving += saving;
        }
        quote.DeliveryCharge -= quote.SlotSaving;
        quote.Total -= quote.SlotSaving;
    }
}

/// <summary>Delivery times the customer can choose for the goods in the cart (BR-91).</summary>
public class GetDeliverySlotsQuery : IRequest<DeliverySlotsModel>
{
    public class Handler : IRequestHandler<GetDeliverySlotsQuery, DeliverySlotsModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<DeliverySlotsModel> Handle(GetDeliverySlotsQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var me = _service.CurrentUserId;
            var now = DateTimeOffset.UtcNow;
            var today = BangladeshTime.DayOf(now);
            var settings = await _settings.GetAsync(cancellationToken);
            var goods = await context.CartItems.Where(c => c.CustomerId == me).Select(c => new { c.Product!.AvailableFrom, c.Product.ExpiresAt }).ToListAsync(cancellationToken);
            var ready = goods.Where(g => g.AvailableFrom > today).Max(g => g.AvailableFrom);
            var (first, last) = SlotRules.Days(ready, today, settings.SlotDaysAhead);
            var days = await SlotRules.DaysAsync(context, first, last, now, settings.SlotLeadMinutes, end => goods.All(g => g.ExpiresAt >= end), cancellationToken);
            return new DeliverySlotsModel { AsSoonAsPossible = ready is null, PreOrderDay = ready, DiscountPercent = settings.SlotDiscountPercent, Days = days };
        }
    }
}

/// <summary>Worker job (BR-91): the packing time of a scheduled order has come. The shops hear it once; the rider search follows by itself.</summary>
public class RemindScheduledPackingCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RemindScheduledPackingCommand, int>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<int> Handle(RemindScheduledPackingCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var due = await _service.Context.Orders
                .Where(o => o.Status == OrderStatus.Placed && o.DispatchFrom != null && o.DispatchFrom <= now && o.PackReminderAt == null)
                .OrderBy(o => o.DispatchFrom).ThenBy(o => o.Id).Take(200).ToListAsync(cancellationToken);
            if (due.Count == 0) return 0;
            var ids = due.Select(o => o.Id).ToList();
            var owners = await _service.Context.ShopOrders.AsNoTracking().Where(s => ids.Contains(s.OrderId))
                .Select(s => new { s.OrderId, s.Shop!.OwnerUserId }).ToListAsync(cancellationToken);
            foreach (var order in due)
            {
                order.PackReminderAt = now;
                await _notifications.QueueAsync(owners.Where(o => o.OrderId == order.Id).Select(o => new NotificationRequest(o.OwnerUserId, NotificationType.OrderPackNow,
                    new object?[] { order.OrderNo, order.SlotStart }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
            }
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return 0; // one of them changed at this moment; nothing was saved, the next run does all of them
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return due.Count;
        }
    }
}

// ------------------------------------------------------------------ admin

public class AdminDeliverySlotModel
{
    public Guid Id { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int? MaxOrders { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Orders already planned for this time from now on.</summary>
    public int PlannedOrders { get; set; }
}

public class GetDeliverySlotsForAdminQuery : IRequest<IReadOnlyList<AdminDeliverySlotModel>>
{
    public class Handler : IRequestHandler<GetDeliverySlotsForAdminQuery, IReadOnlyList<AdminDeliverySlotModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminDeliverySlotModel>> Handle(GetDeliverySlotsForAdminQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var slots = await _service.Context.DeliverySlots.AsNoTracking().OrderBy(s => s.StartTime).ThenBy(s => s.EndTime)
                .Select(s => new AdminDeliverySlotModel { Id = s.Id, StartTime = s.StartTime, EndTime = s.EndTime, MaxOrders = s.MaxOrders, IsActive = s.IsActive })
                .ToListAsync(cancellationToken);
            var planned = await SlotRules.Taken(_service.Context).Where(o => o.SlotStart > now).GroupBy(o => new { o.SlotStart, o.SlotEnd })
                .Select(g => new { g.Key.SlotStart, g.Key.SlotEnd, Count = g.Count() }).ToListAsync(cancellationToken);
            foreach (var slot in slots)
                slot.PlannedOrders = planned.Where(p => SlotRules.TimeOf(p.SlotStart!.Value) == slot.StartTime && SlotRules.TimeOf(p.SlotEnd!.Value) == slot.EndTime).Sum(p => p.Count);
            return slots;
        }
    }
}

/// <summary>Orders keep the time they were placed for, whatever happens to the slot afterwards.</summary>
public class SaveDeliverySlotCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int? MaxOrders { get; set; }
    public bool IsActive { get; set; } = true;

    public class Handler : IRequestHandler<SaveDeliverySlotCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(SaveDeliverySlotCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            if (await context.DeliverySlots.AnyAsync(s => s.Id != request.Id && s.StartTime == request.StartTime && s.EndTime == request.EndTime, cancellationToken))
                throw new ConflictException(ErrorMessages.DeliverySlotExists);
            DeliverySlot slot;
            if (request.Id is { } id)
                slot = await context.DeliverySlots.FirstOrDefaultAsync(s => s.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.DeliverySlotNotFound);
            else
                context.DeliverySlots.Add(slot = new DeliverySlot { Id = Guid.NewGuid() });
            slot.StartTime = request.StartTime;
            slot.EndTime = request.EndTime;
            slot.MaxOrders = request.MaxOrders;
            slot.IsActive = request.IsActive;
            await context.SaveChangesAsync(cancellationToken);
            return slot.Id;
        }
    }
}

public class SaveDeliverySlotCommandValidator : AbstractValidator<SaveDeliverySlotCommand>
{
    public SaveDeliverySlotCommandValidator()
    {
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).WithMessage(ErrorMessages.DeliverySlotTimes);
        RuleFor(x => x.MaxOrders).InclusiveBetween(1, 100_000).When(x => x.MaxOrders is not null);
    }
}

public class DeleteDeliverySlotCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteDeliverySlotCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteDeliverySlotCommand request, CancellationToken cancellationToken)
        {
            if (await _service.Context.DeliverySlots.Where(s => s.Id == request.Id).ExecuteDeleteAsync(cancellationToken) == 0)
                throw new NotFoundException(ErrorMessages.DeliverySlotNotFound);
            return true;
        }
    }
}

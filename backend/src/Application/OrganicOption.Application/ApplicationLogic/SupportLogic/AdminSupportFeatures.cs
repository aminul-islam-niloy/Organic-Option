using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.SupportLogic;

// BR-83: the team's side of customer service (roles support, admin, super-admin).

public class AdminSupportTicketListItemModel : SupportTicketListItemModel
{
    public string Name { get; set; } = string.Empty;
    public AppType App { get; set; }
    public bool IsGuest { get; set; }
    public SupportPriority Priority { get; set; }
    public Guid? AssignedToId { get; set; }
    public string? AssignedToName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>An order of the person, enough to answer without opening the order pages.</summary>
public class SupportOrderModel
{
    public Guid Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal Total { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public IReadOnlyList<string> Shops { get; set; } = Array.Empty<string>();
}

public class AdminSupportTicketModel : AdminSupportTicketListItemModel
{
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Locale { get; set; } = string.Empty;
    public DateTimeOffset? FirstAnsweredAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public int? Rating { get; set; }
    public string? RatingNote { get; set; }
    public DateTimeOffset? MemberSince { get; set; }
    /// <summary>Shop of the person, when they have one.</summary>
    public string? ShopName { get; set; }
    /// <summary>The order the request is about; else the person's last orders.</summary>
    public IReadOnlyList<SupportOrderModel> Orders { get; set; } = Array.Empty<SupportOrderModel>();
    public IReadOnlyList<SupportTicketListItemModel> OtherTickets { get; set; } = Array.Empty<SupportTicketListItemModel>();
    /// <summary>Notes of the team included.</summary>
    public IReadOnlyList<SupportMessageModel> Messages { get; set; } = Array.Empty<SupportMessageModel>();
}

public class SupportCountsModel
{
    public int Open { get; set; }
    public int Answered { get; set; }
    public int Resolved { get; set; }
    public int Closed { get; set; }
    /// <summary>Open or answered requests assigned to the signed-in person / to nobody.</summary>
    public int Mine { get; set; }
    public int Unassigned { get; set; }
    /// <summary>Requests of the last 30 days.</summary>
    public int? AverageFirstAnswerMinutes { get; set; }
    public decimal? AverageRating { get; set; }
    public int RatingCount { get; set; }
}

public class SupportAgentModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class SupportAnswerModel
{
    public FaqTopic Topic { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
}

public enum SupportQueue { All = 0, Mine = 1, Unassigned = 2 }

public class GetSupportTicketsForAdminQuery : PagedRequest, IRequest<PagedResult<AdminSupportTicketListItemModel>>
{
    public SupportTicketStatus? Status { get; set; }
    public SupportQueue Queue { get; set; } = SupportQueue.All;
    public AppType? App { get; set; }
    public FaqTopic? Topic { get; set; }
    public SupportPriority? Priority { get; set; }

    public class Handler : IRequestHandler<GetSupportTicketsForAdminQuery, PagedResult<AdminSupportTicketListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminSupportTicketListItemModel>> Handle(GetSupportTicketsForAdminQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserId;
            var query = _service.Context.SupportTickets.AsNoTracking();
            if (request.Status is { } status) query = query.Where(t => t.Status == status);
            if (request.App is { } app) query = query.Where(t => t.App == app);
            if (request.Topic is { } topic) query = query.Where(t => t.Topic == topic);
            if (request.Priority is { } priority) query = query.Where(t => t.Priority == priority);
            if (request.Queue == SupportQueue.Mine) query = query.Where(t => t.AssignedToId == me);
            if (request.Queue == SupportQueue.Unassigned) query = query.Where(t => t.AssignedToId == null);
            if (SupportMap.Blank(request.SearchValue) is { } search)
                query = query.Where(t => EF.Functions.ILike(t.TicketNo, $"%{search}%") || EF.Functions.ILike(t.Subject, $"%{search}%")
                                         || EF.Functions.ILike(t.Name, $"%{search}%") || EF.Functions.ILike(t.Email, $"%{search}%"));
            // Waiting requests: urgent ones first, then who has waited longest. Everything else: newest first.
            var ordered = request.Status == SupportTicketStatus.Open
                ? query.OrderByDescending(t => t.Priority == SupportPriority.Urgent).ThenByDescending(t => t.Priority == SupportPriority.High)
                    .ThenBy(t => t.LastMessageAt).ThenBy(t => t.Id)
                : query.OrderByDescending(t => t.LastMessageAt).ThenBy(t => t.Id);
            return ordered.Select(t => new AdminSupportTicketListItemModel
                {
                    Id = t.Id, TicketNo = t.TicketNo, Topic = t.Topic, Subject = t.Subject, Status = t.Status, LastMessageAt = t.LastMessageAt,
                    Unread = t.UnreadForSupport, Name = t.Name, App = t.App, IsGuest = t.UserId == null, Priority = t.Priority, AssignedToId = t.AssignedToId,
                    AssignedToName = _service.Context.UserProfiles.Where(u => u.Id == t.AssignedToId).Select(u => u.FirstName).FirstOrDefault(),
                    CreatedAt = t.CreatedDateTime,
                    LastMessage = t.Messages.Where(m => m.Kind != SupportMessageKind.Note).OrderByDescending(m => m.CreatedDateTime).Select(m => m.Body).FirstOrDefault() ?? ""
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class GetSupportCountsQuery : IRequest<SupportCountsModel>
{
    public class Handler : IRequestHandler<GetSupportCountsQuery, SupportCountsModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<SupportCountsModel> Handle(GetSupportCountsQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserId;
            var tickets = _service.Context.SupportTickets.AsNoTracking();
            var byStatus = await tickets.GroupBy(t => t.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
            var active = tickets.Where(t => t.Status == SupportTicketStatus.Open || t.Status == SupportTicketStatus.Answered);
            var since = DateTimeOffset.UtcNow.AddDays(-30);
            var recent = tickets.Where(t => t.CreatedDateTime >= since);
            var minutes = await recent.Where(t => t.FirstAnsweredAt != null)
                .Select(t => (double?)(t.FirstAnsweredAt!.Value - t.CreatedDateTime).TotalMinutes).AverageAsync(cancellationToken);
            var rated = recent.Where(t => t.Rating != null);
            return new SupportCountsModel
            {
                Open = byStatus.GetValueOrDefault(SupportTicketStatus.Open), Answered = byStatus.GetValueOrDefault(SupportTicketStatus.Answered),
                Resolved = byStatus.GetValueOrDefault(SupportTicketStatus.Resolved), Closed = byStatus.GetValueOrDefault(SupportTicketStatus.Closed),
                Mine = await active.CountAsync(t => t.AssignedToId == me, cancellationToken),
                Unassigned = await active.CountAsync(t => t.AssignedToId == null, cancellationToken),
                AverageFirstAnswerMinutes = minutes is { } m ? (int)Math.Round(m) : null,
                RatingCount = await rated.CountAsync(cancellationToken),
                AverageRating = await rated.AverageAsync(t => (decimal?)t.Rating, cancellationToken) is { } r ? Math.Round(r, 1) : null
            };
        }
    }
}

public class GetSupportTicketForAdminQuery : IRequest<AdminSupportTicketModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetSupportTicketForAdminQuery, AdminSupportTicketModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<AdminSupportTicketModel> Handle(GetSupportTicketForAdminQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var t = await context.SupportTickets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
                    ?? throw new NotFoundException(ErrorMessages.SupportTicketNotFound);
            var messages = await context.SupportMessages.AsNoTracking().Where(m => m.TicketId == t.Id)
                .OrderBy(m => m.CreatedDateTime).ThenBy(m => m.Id).Select(SupportMap.Message).ToListAsync(cancellationToken);
            if (t.UnreadForSupport > 0)
                await context.SupportTickets.Where(x => x.Id == t.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.UnreadForSupport, 0), cancellationToken);

            var model = new AdminSupportTicketModel
            {
                Id = t.Id, TicketNo = t.TicketNo, Topic = t.Topic, Subject = t.Subject, Status = t.Status, LastMessageAt = t.LastMessageAt,
                LastMessage = messages.LastOrDefault(m => m.Kind != SupportMessageKind.Note)?.Body ?? string.Empty,
                Name = t.Name, App = t.App, IsGuest = t.UserId is null, Priority = t.Priority, AssignedToId = t.AssignedToId, CreatedAt = t.CreatedDateTime,
                AssignedToName = await context.UserProfiles.Where(u => u.Id == t.AssignedToId).Select(u => u.FirstName).FirstOrDefaultAsync(cancellationToken),
                Email = t.Email, PhoneNumber = t.PhoneNumber, Locale = t.Locale, FirstAnsweredAt = t.FirstAnsweredAt, ResolvedAt = t.ResolvedAt,
                Rating = t.Rating, RatingNote = t.RatingNote, Messages = messages,
                Orders = await OrdersAsync(t, cancellationToken)
            };
            if (t.UserId is not { } userId) return model;

            model.MemberSince = await context.UserProfiles.Where(u => u.Id == userId).Select(u => (DateTimeOffset?)u.CreatedDateTime).FirstOrDefaultAsync(cancellationToken);
            model.ShopName = t.App == AppType.Farmer
                ? await context.Shops.Where(s => s.OwnerUserId == userId).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken) : null;
            model.OtherTickets = await context.SupportTickets.AsNoTracking().Where(x => x.UserId == userId && x.Id != t.Id)
                .OrderByDescending(x => x.LastMessageAt).Take(5)
                .Select(x => new SupportTicketListItemModel { Id = x.Id, TicketNo = x.TicketNo, Topic = x.Topic, Subject = x.Subject, Status = x.Status, LastMessageAt = x.LastMessageAt })
                .ToListAsync(cancellationToken);
            return model;
        }

        private async Task<List<SupportOrderModel>> OrdersAsync(SupportTicket ticket, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var orders = context.Orders.AsNoTracking();
            if (ticket.OrderId is { } orderId) orders = orders.Where(o => o.Id == orderId);
            else if (ticket.UserId is not { } userId) return new List<SupportOrderModel>();
            else orders = ticket.App switch
            {
                AppType.Farmer => orders.Where(o => context.ShopOrders.Any(s => s.OrderId == o.Id && s.Shop!.OwnerUserId == userId)),
                AppType.Rider => orders.Where(o => context.Deliveries.Any(d => d.OrderId == o.Id && d.Rider!.UserId == userId)),
                _ => orders.Where(o => o.CustomerId == userId)
            };
            return await orders.OrderByDescending(o => o.PlacedAt).Take(3)
                .Select(o => new SupportOrderModel
                {
                    Id = o.Id, OrderNo = o.OrderNo, Status = o.Status, PaymentMethod = o.PaymentMethod, PaymentStatus = o.PaymentStatus, Total = o.Total,
                    PlacedAt = o.PlacedAt, DeliveredAt = o.DeliveredAt,
                    Shops = context.ShopOrders.Where(s => s.OrderId == o.Id).Select(s => s.Shop!.Name).ToList()
                })
                .ToListAsync(cancellationToken);
        }
    }
}

/// <summary>An answer to the person, or a note only the team sees.</summary>
public class AnswerSupportTicketCommand : IRequest<Guid>
{
    public Guid TicketId { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsNote { get; set; }
    /// <summary>The answer solves the request.</summary>
    public bool Resolve { get; set; }

    public class Handler : IRequestHandler<AnswerSupportTicketCommand, Guid>
    {
        private readonly ISupportDesk _desk;
        public Handler(ISupportDesk desk) => _desk = desk;

        public Task<Guid> Handle(AnswerSupportTicketCommand request, CancellationToken cancellationToken) =>
            _desk.WriteAsync(new SupportLine(request.TicketId, request.IsNote ? SupportMessageKind.Note : SupportMessageKind.Support, request.Message.Trim(),
                Resolve: request.Resolve && !request.IsNote), cancellationToken);
    }
}

public class AnswerSupportTicketCommandValidator : AbstractValidator<AnswerSupportTicketCommand>
{
    public AnswerSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}

/// <summary>Who works on a request, how urgent it is, its topic and state. Values that are left out stay as they are.</summary>
public class UpdateSupportTicketCommand : IRequest<bool>
{
    public Guid TicketId { get; set; }
    public SupportTicketStatus? Status { get; set; }
    public SupportPriority? Priority { get; set; }
    public FaqTopic? Topic { get; set; }
    public Guid? AssignToId { get; set; }
    public bool Unassign { get; set; }

    public class Handler : IRequestHandler<UpdateSupportTicketCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly ISupportDesk _desk;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, ISupportDesk desk, INotificationService notifications)
        {
            _service = service;
            _desk = desk;
            _notifications = notifications;
        }

        public async Task<bool> Handle(UpdateSupportTicketCommand request, CancellationToken cancellationToken)
        {
            var ticket = await _service.Context.SupportTickets.FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
                         ?? throw new NotFoundException(ErrorMessages.SupportTicketNotFound);
            if (request.Status is { } status && status != ticket.Status)
            {
                ticket.Status = status;
                ticket.ResolvedAt = status is SupportTicketStatus.Resolved or SupportTicketStatus.Closed ? ticket.ResolvedAt ?? DateTimeOffset.UtcNow : null;
            }
            ticket.Priority = request.Priority ?? ticket.Priority;
            ticket.Topic = request.Topic ?? ticket.Topic;
            if (request.Unassign) ticket.AssignedToId = null;
            else if (request.AssignToId is { } agent && agent != ticket.AssignedToId)
            {
                if (!await SupportTeam.Of(_service.Context).AnyAsync(u => u.Id == agent, cancellationToken))
                    throw new BadRequestException(ErrorMessages.SupportAgentNotFound);
                ticket.AssignedToId = agent;
                if (agent != _service.CurrentUserId)
                    await _notifications.QueueAsync(new NotificationRequest(agent, NotificationType.SupportAssigned, new object?[] { ticket.TicketNo, ticket.Subject },
                        $"/support?ticket={ticket.Id}", nameof(SupportTicket), ticket.Id), cancellationToken);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            await _desk.PublishAsync(ticket, cancellationToken);
            return true;
        }
    }
}

public class UpdateSupportTicketCommandValidator : AbstractValidator<UpdateSupportTicketCommand>
{
    public UpdateSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Topic).IsInEnum();
    }
}

internal static class SupportTeam
{
    public static IQueryable<UserProfile> Of(ICoreDbContext context) => context.UserProfiles.AsNoTracking()
        .Where(u => u.Status == UserStatus.Active && (u.Roles & (UserRoles.Support | UserRoles.Admin | UserRoles.SuperAdmin)) != 0);
}

/// <summary>People a request can be given to.</summary>
public class GetSupportAgentsQuery : IRequest<IReadOnlyList<SupportAgentModel>>
{
    public class Handler : IRequestHandler<GetSupportAgentsQuery, IReadOnlyList<SupportAgentModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<SupportAgentModel>> Handle(GetSupportAgentsQuery request, CancellationToken cancellationToken) =>
            await SupportTeam.Of(_service.Context).OrderBy(u => u.FirstName).ThenBy(u => u.Id)
                .Select(u => new SupportAgentModel { Id = u.Id, Name = u.FirstName + " " + u.LastName }).ToListAsync(cancellationToken);
    }
}

/// <summary>Help-centre answers in the language of the person, ready to put into a reply.</summary>
public class GetSupportAnswersQuery : IRequest<IReadOnlyList<SupportAnswerModel>>
{
    public AppType App { get; set; } = AppType.Customer;
    public bool Bangla { get; set; }

    public class Handler : IRequestHandler<GetSupportAnswersQuery, IReadOnlyList<SupportAnswerModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<SupportAnswerModel>> Handle(GetSupportAnswersQuery request, CancellationToken cancellationToken)
        {
            var audience = request.App switch { AppType.Farmer => BlogAudience.Farmer, AppType.Rider => BlogAudience.Rider, _ => BlogAudience.Customer };
            var items = await _service.Context.FaqItems.AsNoTracking().Where(f => f.IsPublished && (f.Audience & audience) != 0)
                .OrderBy(f => f.Topic).ThenBy(f => f.SortOrder).ThenBy(f => f.Id).ToListAsync(cancellationToken);
            return items.Select(f => new SupportAnswerModel
            {
                Topic = f.Topic, Question = ContentPageRules.Pick(request.Bangla, f.QuestionEn, f.QuestionBn),
                // The conversation is plain text: bold marks of the help centre are left out.
                Answer = ContentPageRules.Pick(request.Bangla, f.AnswerEn, f.AnswerBn).Replace("**", string.Empty)
            }).ToList();
        }
    }
}

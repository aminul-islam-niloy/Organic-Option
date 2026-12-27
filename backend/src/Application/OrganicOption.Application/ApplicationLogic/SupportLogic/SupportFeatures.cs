using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.SupportLogic;

// BR-83: the person's side of customer service — signed in, or a guest with the key of the request.

public class SupportTicketListItemModel
{
    public Guid Id { get; set; }
    public string TicketNo { get; set; } = string.Empty;
    public FaqTopic Topic { get; set; }
    public string Subject { get; set; } = string.Empty;
    public SupportTicketStatus Status { get; set; }
    public string LastMessage { get; set; } = string.Empty;
    public DateTimeOffset LastMessageAt { get; set; }
    public int Unread { get; set; }
}

public class SupportMessageModel
{
    public Guid Id { get; set; }
    public SupportMessageKind Kind { get; set; }
    /// <summary>First name for our team, full name for the person.</summary>
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    [PrivateFile] public string? PhotoUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class SupportTicketModel : SupportTicketListItemModel
{
    public Guid? OrderId { get; set; }
    public string? OrderNo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int? Rating { get; set; }
    public string? RatingNote { get; set; }
    public IReadOnlyList<SupportMessageModel> Messages { get; set; } = Array.Empty<SupportMessageModel>();
}

public class SupportInfoModel
{
    /// <summary>Hours of the day in Bangladesh time.</summary>
    public int OpenHour { get; set; }
    public int CloseHour { get; set; }
    public bool IsOpenNow { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    /// <summary>Requests of the signed-in person with an answer that was not read yet.</summary>
    public int Unread { get; set; }
}

public class SupportTicketCreatedModel
{
    public Guid Id { get; set; }
    public string TicketNo { get; set; } = string.Empty;
    /// <summary>Guests only: opens the request later. The app keeps it on the device; the e-mail link has it too.</summary>
    public string? AccessKey { get; set; }
}

internal static class SupportMap
{
    public static readonly System.Linq.Expressions.Expression<Func<SupportMessage, SupportMessageModel>> Message = m => new SupportMessageModel
    {
        Id = m.Id, Kind = m.Kind, AuthorName = m.AuthorName, Body = m.Body, PhotoUrl = m.PhotoUrl, CreatedAt = m.CreatedDateTime
    };

    public static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public class GetSupportInfoQuery : IRequest<SupportInfoModel>
{
    public AppType App { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<GetSupportInfoQuery, SupportInfoModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<SupportInfoModel> Handle(GetSupportInfoQuery request, CancellationToken cancellationToken)
        {
            var s = await _settings.GetAsync(cancellationToken);
            var hour = DateTimeOffset.UtcNow.ToOffset(BangladeshTime.Offset).Hour;
            return new SupportInfoModel
            {
                OpenHour = s.SupportOpenHour, CloseHour = s.SupportCloseHour,
                PhoneNumber = SupportMap.Blank(s.SupportPhone), Email = SupportMap.Blank(s.SupportEmail),
                // 20 → 2 is a night shift.
                IsOpenNow = s.SupportOpenHour < s.SupportCloseHour
                    ? hour >= s.SupportOpenHour && hour < s.SupportCloseHour
                    : hour >= s.SupportOpenHour || hour < s.SupportCloseHour,
                Unread = _service.CurrentUserIdOrNull is { } me
                    ? await _service.Context.SupportTickets.CountAsync(t => t.UserId == me && t.App == request.App && t.UnreadForUser > 0, cancellationToken)
                    : 0
            };
        }
    }
}

public class CreateSupportTicketCommand : IRequest<SupportTicketCreatedModel>
{
    public const int MaxOpen = 10;

    public AppType App { get; set; } = AppType.Customer;
    public FaqTopic Topic { get; set; } = FaqTopic.Other;
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    /// <summary>An order of the signed-in person this is about.</summary>
    public Guid? OrderId { get; set; }
    /// <summary>Guests only.</summary>
    public string? Name { get; set; }
    public string? Email { get; set; }

    public class Handler : IRequestHandler<CreateSupportTicketCommand, SupportTicketCreatedModel>
    {
        private readonly ICoreService _service;
        private readonly ISupportDesk _desk;

        public Handler(ICoreService service, ISupportDesk desk)
        {
            _service = service;
            _desk = desk;
        }

        public async Task<SupportTicketCreatedModel> Handle(CreateSupportTicketCommand request, CancellationToken cancellationToken)
        {
            var profile = _service.CurrentUserIdOrNull is null ? null : await _service.GetActiveProfileAsync(cancellationToken);
            var name = profile?.FullName ?? SupportMap.Blank(request.Name) ?? throw new ValidationException(nameof(request.Name), ErrorMessages.SupportNameRequired);
            var email = profile?.Email ?? SupportMap.Blank(request.Email)?.ToLowerInvariant() ?? throw new ValidationException(nameof(request.Email), ErrorMessages.SupportEmailRequired);

            var mine = _service.Context.SupportTickets.Where(t => profile != null ? t.UserId == profile.Id : t.UserId == null && t.Email == email);
            if (await mine.CountAsync(t => t.Status == SupportTicketStatus.Open || t.Status == SupportTicketStatus.Answered, cancellationToken) >= MaxOpen)
                throw new ConflictException(ErrorMessages.SupportTooManyOpen);
            if (request.OrderId is { } orderId && !await IsMyOrderAsync(orderId, profile?.Id, cancellationToken))
                throw new BadRequestException(ErrorMessages.SupportOrderNotYours);

            var ticket = new SupportTicket
            {
                Id = Guid.NewGuid(), UserId = profile?.Id, Name = name, Email = email, PhoneNumber = profile?.PhoneNumber, App = request.App,
                Topic = request.Topic, Subject = request.Subject.Trim(), OrderId = request.OrderId, Locale = _service.CurrentLocale,
                Priority = request.Topic == FaqTopic.Safety ? SupportPriority.High : SupportPriority.Normal,
                AccessKey = profile is null ? SupportDesk.NewKey() : null
            };
            await _desk.OpenAsync(ticket, request.Message.Trim(), cancellationToken);
            return new SupportTicketCreatedModel { Id = ticket.Id, TicketNo = ticket.TicketNo, AccessKey = ticket.AccessKey };
        }

        private async Task<bool> IsMyOrderAsync(Guid orderId, Guid? userId, CancellationToken cancellationToken) => userId is { } me && (
            await _service.Context.Orders.AnyAsync(o => o.Id == orderId && o.CustomerId == me, cancellationToken)
            || await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == orderId && s.Shop!.OwnerUserId == me, cancellationToken)
            || await _service.Context.Deliveries.AnyAsync(d => d.OrderId == orderId && d.Rider!.UserId == me, cancellationToken));
    }
}

public class CreateSupportTicketCommandValidator : AbstractValidator<CreateSupportTicketCommand>
{
    public CreateSupportTicketCommandValidator()
    {
        RuleFor(x => x.App).IsInEnum().NotEqual(AppType.Admin);
        RuleFor(x => x.Topic).IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Name).MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

public class GetMySupportTicketsQuery : PagedRequest, IRequest<PagedResult<SupportTicketListItemModel>>
{
    public AppType App { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<GetMySupportTicketsQuery, PagedResult<SupportTicketListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<SupportTicketListItemModel>> Handle(GetMySupportTicketsQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserId;
            return _service.Context.SupportTickets.AsNoTracking().Where(t => t.UserId == me && t.App == request.App)
                .OrderByDescending(t => t.LastMessageAt).ThenBy(t => t.Id)
                .Select(t => new SupportTicketListItemModel
                {
                    Id = t.Id, TicketNo = t.TicketNo, Topic = t.Topic, Subject = t.Subject, Status = t.Status, LastMessageAt = t.LastMessageAt,
                    Unread = t.UnreadForUser,
                    LastMessage = t.Messages.Where(m => m.Kind != SupportMessageKind.Note).OrderByDescending(m => m.CreatedDateTime).Select(m => m.Body).FirstOrDefault() ?? ""
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class GetSupportTicketQuery : IRequest<SupportTicketModel>
{
    public Guid Id { get; set; }
    public string? AccessKey { get; set; }

    public class Handler : IRequestHandler<GetSupportTicketQuery, SupportTicketModel>
    {
        private readonly ICoreService _service;
        private readonly ISupportDesk _desk;

        public Handler(ICoreService service, ISupportDesk desk)
        {
            _service = service;
            _desk = desk;
        }

        public async Task<SupportTicketModel> Handle(GetSupportTicketQuery request, CancellationToken cancellationToken)
        {
            var ticket = await _desk.FindMineAsync(request.Id, request.AccessKey, cancellationToken);
            var messages = await _service.Context.SupportMessages.AsNoTracking()
                .Where(m => m.TicketId == ticket.Id && m.Kind != SupportMessageKind.Note)
                .OrderBy(m => m.CreatedDateTime).ThenBy(m => m.Id).Select(SupportMap.Message).ToListAsync(cancellationToken);
            if (ticket.UnreadForUser > 0) // opening the conversation is reading it
                await _service.Context.SupportTickets.Where(t => t.Id == ticket.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.UnreadForUser, 0), cancellationToken);
            return new SupportTicketModel
            {
                Id = ticket.Id, TicketNo = ticket.TicketNo, Topic = ticket.Topic, Subject = ticket.Subject, Status = ticket.Status,
                LastMessageAt = ticket.LastMessageAt, LastMessage = messages.LastOrDefault()?.Body ?? string.Empty, OrderId = ticket.OrderId,
                OrderNo = ticket.OrderId is { } orderId
                    ? await _service.Context.Orders.Where(o => o.Id == orderId).Select(o => o.OrderNo).FirstOrDefaultAsync(cancellationToken) : null,
                CreatedAt = ticket.CreatedDateTime, Rating = ticket.Rating, RatingNote = ticket.RatingNote, Messages = messages
            };
        }
    }
}

public class ReplySupportTicketCommand : IRequest<Guid>
{
    public Guid TicketId { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? AccessKey { get; set; }

    public class Handler : IRequestHandler<ReplySupportTicketCommand, Guid>
    {
        private readonly ISupportDesk _desk;
        public Handler(ISupportDesk desk) => _desk = desk;

        public Task<Guid> Handle(ReplySupportTicketCommand request, CancellationToken cancellationToken) =>
            _desk.WriteAsync(new SupportLine(request.TicketId, SupportMessageKind.User, request.Message.Trim(), AccessKey: request.AccessKey), cancellationToken);
    }
}

public class ReplySupportTicketCommandValidator : AbstractValidator<ReplySupportTicketCommand>
{
    public ReplySupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}

/// <summary>A photo as its own line of the conversation; signed-in people and our team.</summary>
public class AddSupportPhotoCommand : IRequest<string>
{
    public const int MaxPhotos = 20;
    public Guid TicketId { get; set; }
    /// <summary>Set by the admin endpoint; the person's endpoint leaves it false (own requests only).</summary>
    public bool AsSupport { get; set; }
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<AddSupportPhotoCommand, string>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;
        private readonly IPrivateFileLinks _links;
        private readonly ISupportDesk _desk;

        public Handler(ICoreService service, IPictureStorage pictures, IPrivateFileLinks links, ISupportDesk desk)
        {
            _service = service;
            _pictures = pictures;
            _links = links;
            _desk = desk;
        }

        public async Task<string> Handle(AddSupportPhotoCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            if (!request.AsSupport) await _desk.FindMineAsync(request.TicketId, null, cancellationToken);
            var photos = await _service.Context.SupportMessages.CountAsync(m => m.TicketId == request.TicketId && m.PhotoUrl != null, cancellationToken);
            if (photos >= MaxPhotos) throw new BadRequestException(ErrorMessages.SupportPhotoLimit);

            var stored = await _pictures.SaveSingleAsync(request.Content, $"{PrivateFolders.Support}/{request.TicketId}", cancellationToken);
            await _desk.WriteAsync(new SupportLine(request.TicketId, request.AsSupport ? SupportMessageKind.Support : SupportMessageKind.User,
                string.Empty, stored.Url), cancellationToken);
            return _links.For(stored.Url)!;
        }
    }
}

/// <summary>The person says the problem is solved and may rate the help.</summary>
public class ResolveSupportTicketCommand : IRequest<bool>
{
    public Guid TicketId { get; set; }
    public string? AccessKey { get; set; }
    public int? Rating { get; set; }
    public string? RatingNote { get; set; }

    public class Handler : IRequestHandler<ResolveSupportTicketCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly ISupportDesk _desk;

        public Handler(ICoreService service, ISupportDesk desk)
        {
            _service = service;
            _desk = desk;
        }

        public async Task<bool> Handle(ResolveSupportTicketCommand request, CancellationToken cancellationToken)
        {
            var ticket = await _desk.FindMineAsync(request.TicketId, request.AccessKey, cancellationToken);
            if (ticket.Status is SupportTicketStatus.Open or SupportTicketStatus.Answered)
            {
                ticket.Status = SupportTicketStatus.Resolved;
                ticket.ResolvedAt = DateTimeOffset.UtcNow;
                ticket.UnreadForSupport = 0;
            }
            if (request.Rating is { } stars)
            {
                ticket.Rating = stars;
                ticket.RatingNote = SupportMap.Blank(request.RatingNote);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _desk.PublishAsync(ticket, cancellationToken);
            return true;
        }
    }
}

public class ResolveSupportTicketCommandValidator : AbstractValidator<ResolveSupportTicketCommand>
{
    public ResolveSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.RatingNote).MaximumLength(500);
    }
}

/// <summary>Worker: quiet answered requests count as solved, quiet solved ones are closed (<c>Support.AutoCloseDays</c>).</summary>
public class CloseQuietSupportTicketsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<CloseQuietSupportTicketsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<int> Handle(CloseQuietSupportTicketsCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var quietSince = now.AddDays(-(await _settings.GetAsync(cancellationToken)).SupportAutoCloseDays);
            var closed = await _service.Context.SupportTickets.Where(t => t.Status == SupportTicketStatus.Resolved && t.ResolvedAt < quietSince)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, SupportTicketStatus.Closed).SetProperty(t => t.LastModifiedDateTime, now), cancellationToken);
            var solved = await _service.Context.SupportTickets.Where(t => t.Status == SupportTicketStatus.Answered && t.LastMessageAt < quietSince)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, SupportTicketStatus.Resolved).SetProperty(t => t.ResolvedAt, now)
                    .SetProperty(t => t.LastModifiedDateTime, now), cancellationToken);
            return closed + solved;
        }
    }
}

using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

public class SmsMessageModel
{
    public Guid Id { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public string? PersonName { get; set; }
    public SmsKind Kind { get; set; }
    public SmsStatus Status { get; set; }
    /// <summary>A code is shown as dots.</summary>
    public string Text { get; set; } = string.Empty;
    public int Parts { get; set; }
    public decimal Cost { get; set; }
    public int Tries { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}

public class SmsKindCountModel
{
    public SmsKind Kind { get; set; }
    public int Messages { get; set; }
    public int Parts { get; set; }
    public decimal Cost { get; set; }
}

public class SmsSummaryModel
{
    /// <summary>Name of the provider; empty while there is none.</summary>
    public string Provider { get; set; } = string.Empty;
    public bool IsConfigured { get; set; }
    /// <summary>Every SMS goes to the mail catcher of this computer, to no phone.</summary>
    public bool IsTest { get; set; }
    /// <summary>Used in this month; a long text counts as several.</summary>
    public int Parts { get; set; }
    public int MonthlyLimit { get; set; }
    public decimal Cost { get; set; }
    public int Waiting { get; set; }
    /// <summary>In this month.</summary>
    public int Failed { get; set; }
    public int OverLimit { get; set; }
    public IReadOnlyList<SmsKindCountModel> Kinds { get; set; } = Array.Empty<SmsKindCountModel>();
}

/// <summary>BR-131: the SMS that were sent or wait, newest first.</summary>
public class GetSmsMessagesQuery : PagedRequest, IRequest<PagedResult<SmsMessageModel>>
{
    public SmsKind? Kind { get; set; }
    public SmsStatus? Status { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetSmsMessagesQuery, PagedResult<SmsMessageModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<SmsMessageModel>> Handle(GetSmsMessagesQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            IQueryable<SmsMessage> query = c.SmsMessages.AsNoTracking();
            if (request.Kind is { } kind) query = query.Where(m => m.Kind == kind);
            if (request.Status is { } status) query = query.Where(m => m.Status == status);
            if (request.From is { } from) query = query.Where(m => m.CreatedDateTime >= from.ToUniversalTime());
            if (request.To is { } to) query = query.Where(m => m.CreatedDateTime < to.ToUniversalTime());
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var typed = request.SearchValue.Trim();
                var term = $"%{typed}%";
                query = PhoneNumbers.Normalize(typed) is { } phone
                    ? query.Where(m => m.PhoneNumber == phone)
                    : query.Where(m => EF.Functions.ILike(m.PhoneNumber, term) || EF.Functions.ILike(m.Text, term)
                                       || c.UserProfiles.Any(u => u.Id == m.UserId && EF.Functions.ILike(u.FirstName + " " + u.LastName, term)));
            }
            return query.OrderByDescending(m => m.CreatedDateTime).ThenBy(m => m.Id)
                .Select(m => new SmsMessageModel
                {
                    Id = m.Id, PhoneNumber = m.PhoneNumber, UserId = m.UserId,
                    PersonName = c.UserProfiles.Where(u => u.Id == m.UserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
                    Kind = m.Kind, Status = m.Status, Text = m.Text, Parts = m.Parts, Cost = m.Cost, Tries = m.Tries, Error = m.Error,
                    CreatedDateTime = m.CreatedDateTime, SentAt = m.SentAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>BR-131: this month's SMS with their cost, and whether a provider is set up.</summary>
public class GetSmsSummaryQuery : IRequest<SmsSummaryModel>
{
    public class Handler : IRequestHandler<GetSmsSummaryQuery, SmsSummaryModel>
    {
        private readonly ICoreService _service;
        private readonly ISmsSender _sender;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, ISmsSender sender, IPlatformSettings settings)
        {
            _service = service;
            _sender = sender;
            _settings = settings;
        }

        public async Task<SmsSummaryModel> Handle(GetSmsSummaryQuery request, CancellationToken cancellationToken)
        {
            var start = SmsOutbox.MonthStart();
            var messages = _service.Context.SmsMessages.AsNoTracking();
            var kinds = await messages.Where(m => m.SentAt >= start).GroupBy(m => m.Kind)
                .Select(g => new SmsKindCountModel { Kind = g.Key, Messages = g.Count(), Parts = g.Sum(m => m.Parts), Cost = g.Sum(m => m.Cost) }).ToListAsync(cancellationToken);
            var others = await messages.Where(m => m.Status == SmsStatus.Waiting || (m.CreatedDateTime >= start && m.Status != SmsStatus.Sent)).GroupBy(m => m.Status)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
            return new SmsSummaryModel
            {
                Provider = _sender.Provider, IsConfigured = _sender.IsConfigured, IsTest = _sender.Provider == "Test",
                Parts = kinds.Sum(k => k.Parts), Cost = kinds.Sum(k => k.Cost), MonthlyLimit = (await _settings.GetAsync(cancellationToken)).SmsMonthlyLimit,
                Waiting = others.GetValueOrDefault(SmsStatus.Waiting), Failed = others.GetValueOrDefault(SmsStatus.Failed), OverLimit = others.GetValueOrDefault(SmsStatus.OverLimit),
                Kinds = kinds.OrderByDescending(k => k.Parts).ToList()
            };
        }
    }
}

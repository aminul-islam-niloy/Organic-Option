using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ContentLogic;

// BR-75: information pages (terms, privacy, refund policy, about …) and the help-centre FAQ, per app, in en + bn.

public class ContentPageListItemModel
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public BlogAudience Audience { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class ContentPageModel : ContentPageListItemModel
{
    /// <summary>Markdown (headings, lists, bold, links).</summary>
    public string Body { get; set; } = string.Empty;
}

public class FaqItemModel
{
    public Guid Id { get; set; }
    public FaqTopic Topic { get; set; }
    public string Question { get; set; } = string.Empty;
    /// <summary>Markdown.</summary>
    public string Answer { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

internal static class ContentPageRules
{
    /// <summary>Only one app (customer, farmer or rider) may be asked for at a time.</summary>
    public static BlogAudience Single(BlogAudience audience) =>
        audience is BlogAudience.Customer or BlogAudience.Farmer or BlogAudience.Rider ? audience : BlogAudience.Customer;

    /// <summary>A page written for fewer apps wins over a general one with the same address.</summary>
    public static int Specificity(BlogAudience audience) => System.Numerics.BitOperations.PopCount((uint)audience);

    public static string Pick(bool bangla, string en, string bn) => bangla && !string.IsNullOrWhiteSpace(bn) ? bn : en;
}

public class GetContentPagesQuery : IRequest<IReadOnlyList<ContentPageListItemModel>>
{
    public BlogAudience Audience { get; set; } = BlogAudience.Customer;

    public class Handler : IRequestHandler<GetContentPagesQuery, IReadOnlyList<ContentPageListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<ContentPageListItemModel>> Handle(GetContentPagesQuery request, CancellationToken cancellationToken)
        {
            var audience = ContentPageRules.Single(request.Audience);
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var rows = await _service.Context.ContentPages.AsNoTracking()
                .Where(p => p.IsPublished && (p.Audience & audience) != 0)
                .Select(p => new { p.Id, p.Slug, p.Audience, p.TitleEn, p.TitleBn, p.SortOrder, UpdatedAt = p.LastModifiedDateTime ?? p.CreatedDateTime })
                .ToListAsync(cancellationToken);

            return rows.GroupBy(p => p.Slug)
                .Select(g => g.OrderBy(p => ContentPageRules.Specificity(p.Audience)).First())
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Slug)
                .Select(p => new ContentPageListItemModel
                {
                    Id = p.Id, Slug = p.Slug, Audience = p.Audience, SortOrder = p.SortOrder, UpdatedAt = p.UpdatedAt,
                    Title = ContentPageRules.Pick(bangla, p.TitleEn, p.TitleBn)
                })
                .ToList();
        }
    }
}

public class GetContentPageQuery : IRequest<ContentPageModel>
{
    public string Slug { get; set; } = string.Empty;
    public BlogAudience Audience { get; set; } = BlogAudience.Customer;

    public class Handler : IRequestHandler<GetContentPageQuery, ContentPageModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ContentPageModel> Handle(GetContentPageQuery request, CancellationToken cancellationToken)
        {
            var audience = ContentPageRules.Single(request.Audience);
            var slug = request.Slug.Trim().ToLowerInvariant();
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var pages = await _service.Context.ContentPages.AsNoTracking()
                .Where(p => p.IsPublished && p.Slug == slug && (p.Audience & audience) != 0)
                .ToListAsync(cancellationToken);
            var page = pages.OrderBy(p => ContentPageRules.Specificity(p.Audience)).FirstOrDefault()
                       ?? throw new NotFoundException(ErrorMessages.ContentPageNotFound);

            return new ContentPageModel
            {
                Id = page.Id, Slug = page.Slug, Audience = page.Audience, SortOrder = page.SortOrder,
                UpdatedAt = page.LastModifiedDateTime ?? page.CreatedDateTime,
                Title = ContentPageRules.Pick(bangla, page.TitleEn, page.TitleBn),
                Body = ContentPageRules.Pick(bangla, page.BodyEn, page.BodyBn)
            };
        }
    }
}

public class GetFaqQuery : IRequest<IReadOnlyList<FaqItemModel>>
{
    public BlogAudience Audience { get; set; } = BlogAudience.Customer;

    public class Handler : IRequestHandler<GetFaqQuery, IReadOnlyList<FaqItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<FaqItemModel>> Handle(GetFaqQuery request, CancellationToken cancellationToken)
        {
            var audience = ContentPageRules.Single(request.Audience);
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var rows = await _service.Context.FaqItems.AsNoTracking()
                .Where(f => f.IsPublished && (f.Audience & audience) != 0)
                .OrderBy(f => f.Topic).ThenBy(f => f.SortOrder).ThenBy(f => f.Id)
                .ToListAsync(cancellationToken);

            return rows.Select(f => new FaqItemModel
            {
                Id = f.Id, Topic = f.Topic, SortOrder = f.SortOrder,
                Question = ContentPageRules.Pick(bangla, f.QuestionEn, f.QuestionBn),
                Answer = ContentPageRules.Pick(bangla, f.AnswerEn, f.AnswerBn)
            }).ToList();
        }
    }
}

// ------------------------------------------------------------------ admin (A-content: pages + help centre)

public class AdminContentPageModel
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public BlogAudience Audience { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class GetContentPagesForAdminQuery : IRequest<IReadOnlyList<AdminContentPageModel>>
{
    public class Handler : IRequestHandler<GetContentPagesForAdminQuery, IReadOnlyList<AdminContentPageModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminContentPageModel>> Handle(GetContentPagesForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.ContentPages.AsNoTracking()
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Slug).ThenBy(p => p.Audience)
                .Select(p => new AdminContentPageModel
                {
                    Id = p.Id, Slug = p.Slug, Audience = p.Audience, TitleEn = p.TitleEn, TitleBn = p.TitleBn, BodyEn = p.BodyEn,
                    BodyBn = p.BodyBn, IsPublished = p.IsPublished, SortOrder = p.SortOrder,
                    UpdatedAt = p.LastModifiedDateTime ?? p.CreatedDateTime
                })
                .ToListAsync(cancellationToken);
    }
}

public class UpsertContentPageCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    /// <summary>Address of the page: lower-case words with dashes (terms, privacy, refund-policy …).</summary>
    public string Slug { get; set; } = string.Empty;
    /// <summary>Apps that show the page (flags: customer 1, farmer 2, rider 4, all 7).</summary>
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public int SortOrder { get; set; }

    public class Handler : IRequestHandler<UpsertContentPageCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertContentPageCommand request, CancellationToken cancellationToken)
        {
            var slug = request.Slug.Trim().ToLowerInvariant();
            if (await _service.Context.ContentPages.AnyAsync(p => p.Slug == slug && p.Audience == request.Audience && p.Id != request.Id, cancellationToken))
                throw new ConflictException(ErrorMessages.ContentPageExists);

            ContentPage page;
            if (request.Id is { } id)
                page = await _service.Context.ContentPages.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.ContentPageNotFound);
            else
            {
                page = new ContentPage { Id = Guid.NewGuid() };
                _service.Context.ContentPages.Add(page);
            }

            page.Slug = slug;
            page.Audience = request.Audience;
            page.TitleEn = request.TitleEn.Trim();
            page.TitleBn = request.TitleBn.Trim();
            page.BodyEn = request.BodyEn.Trim();
            page.BodyBn = request.BodyBn.Trim();
            page.IsPublished = request.IsPublished;
            page.SortOrder = request.SortOrder;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return page.Id;
        }
    }
}

public class UpsertContentPageCommandValidator : AbstractValidator<UpsertContentPageCommand>
{
    public UpsertContentPageCommandValidator()
    {
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(60).Matches("^[a-z0-9]+(-[a-z0-9]+)*$")
            .WithMessage("Use lower-case letters, digits and dashes, e.g. refund-policy.");
        RuleFor(x => x.Audience).Must(a => a != 0 && (a & ~BlogAudience.All) == 0).WithMessage("Choose at least one app.");
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleBn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BodyEn).NotEmpty().MaximumLength(100_000);
        RuleFor(x => x.BodyBn).NotEmpty().MaximumLength(100_000);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}

public class DeleteContentPageCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteContentPageCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteContentPageCommand request, CancellationToken cancellationToken)
        {
            var page = await _service.Context.ContentPages.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.ContentPageNotFound);
            _service.Context.ContentPages.Remove(page); // soft delete
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class AdminFaqItemModel
{
    public Guid Id { get; set; }
    public BlogAudience Audience { get; set; }
    public FaqTopic Topic { get; set; }
    public string QuestionEn { get; set; } = string.Empty;
    public string QuestionBn { get; set; } = string.Empty;
    public string AnswerEn { get; set; } = string.Empty;
    public string AnswerBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class GetFaqItemsForAdminQuery : IRequest<IReadOnlyList<AdminFaqItemModel>>
{
    public class Handler : IRequestHandler<GetFaqItemsForAdminQuery, IReadOnlyList<AdminFaqItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminFaqItemModel>> Handle(GetFaqItemsForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.FaqItems.AsNoTracking()
                .OrderBy(f => f.Topic).ThenBy(f => f.SortOrder).ThenBy(f => f.Id)
                .Select(f => new AdminFaqItemModel
                {
                    Id = f.Id, Audience = f.Audience, Topic = f.Topic, QuestionEn = f.QuestionEn, QuestionBn = f.QuestionBn,
                    AnswerEn = f.AnswerEn, AnswerBn = f.AnswerBn, IsPublished = f.IsPublished, SortOrder = f.SortOrder,
                    UpdatedAt = f.LastModifiedDateTime ?? f.CreatedDateTime
                })
                .ToListAsync(cancellationToken);
    }
}

public class UpsertFaqItemCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public FaqTopic Topic { get; set; } = FaqTopic.Other;
    public string QuestionEn { get; set; } = string.Empty;
    public string QuestionBn { get; set; } = string.Empty;
    public string AnswerEn { get; set; } = string.Empty;
    public string AnswerBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public int SortOrder { get; set; }

    public class Handler : IRequestHandler<UpsertFaqItemCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertFaqItemCommand request, CancellationToken cancellationToken)
        {
            FaqItem item;
            if (request.Id is { } id)
                item = await _service.Context.FaqItems.FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.FaqItemNotFound);
            else
            {
                item = new FaqItem { Id = Guid.NewGuid() };
                _service.Context.FaqItems.Add(item);
            }

            item.Audience = request.Audience;
            item.Topic = request.Topic;
            item.QuestionEn = request.QuestionEn.Trim();
            item.QuestionBn = request.QuestionBn.Trim();
            item.AnswerEn = request.AnswerEn.Trim();
            item.AnswerBn = request.AnswerBn.Trim();
            item.IsPublished = request.IsPublished;
            item.SortOrder = request.SortOrder;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return item.Id;
        }
    }
}

public class UpsertFaqItemCommandValidator : AbstractValidator<UpsertFaqItemCommand>
{
    public UpsertFaqItemCommandValidator()
    {
        RuleFor(x => x.Audience).Must(a => a != 0 && (a & ~BlogAudience.All) == 0).WithMessage("Choose at least one app.");
        RuleFor(x => x.Topic).IsInEnum();
        RuleFor(x => x.QuestionEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.QuestionBn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.AnswerEn).NotEmpty().MaximumLength(10_000);
        RuleFor(x => x.AnswerBn).NotEmpty().MaximumLength(10_000);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}

public class DeleteFaqItemCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteFaqItemCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteFaqItemCommand request, CancellationToken cancellationToken)
        {
            var item = await _service.Context.FaqItems.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.FaqItemNotFound);
            _service.Context.FaqItems.Remove(item); // soft delete
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

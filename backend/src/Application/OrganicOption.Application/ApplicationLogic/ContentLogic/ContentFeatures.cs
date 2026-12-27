using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ContentLogic;

// ------------------------------------------------------------------ blog / farmer aid (BR-72)

public class BlogListItemModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; }
    public AgriBranch? Branch { get; set; }
    public BlogAudience Audience { get; set; }
    public BlogStatus Status { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int ViewCount { get; set; }
    /// <summary>Comments that everybody sees (BR-119).</summary>
    public int CommentCount { get; set; }
}

public class BlogDetailModel : BlogListItemModel
{
    public string Content { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
}

/// <summary>Both languages of a post, for the editor.</summary>
public class AdminBlogModel
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string SummaryEn { get; set; } = string.Empty;
    public string SummaryBn { get; set; } = string.Empty;
    public string ContentEn { get; set; } = string.Empty;
    public string ContentBn { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; }
    public AgriBranch? Branch { get; set; }
    public BlogAudience Audience { get; set; }
    public BlogStatus Status { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int ViewCount { get; set; }
}

public class GetPublishedBlogsQuery : PagedRequest, IRequest<PagedResult<BlogListItemModel>>
{
    public BlogCategory? Category { get; set; }
    /// <summary>Farmer aid: only posts for this branch of agriculture.</summary>
    public AgriBranch? Branch { get; set; }
    /// <summary>Limits to posts for this audience (customer/farmer/rider); posts for everyone are always included.</summary>
    public BlogAudience? Audience { get; set; }

    public class Handler : IRequestHandler<GetPublishedBlogsQuery, PagedResult<BlogListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<BlogListItemModel>> Handle(GetPublishedBlogsQuery request, CancellationToken cancellationToken)
        {
            var query = BlogMap.Filter(_service.Context.BlogPosts.AsNoTracking().Where(b => b.Status == BlogStatus.Published),
                request.Category, request.Branch, request.Audience, request.SearchValue);
            return query.OrderByDescending(b => b.PublishedAt).ThenBy(b => b.Id).Select(BlogMap.ListItem(_service.CurrentLocale == Locales.Bangla))
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

internal static class BlogMap
{
    public static IQueryable<BlogPost> Filter(IQueryable<BlogPost> query, BlogCategory? category, AgriBranch? branch, BlogAudience? audience, string? search)
    {
        if (category is { } c) query = query.Where(b => b.Category == c);
        if (branch is { } r) query = query.Where(b => b.Branch == r);
        if (audience is { } a and not BlogAudience.None) query = query.Where(b => (b.Audience & a) != 0);
        if (string.IsNullOrWhiteSpace(search)) return query;
        var term = $"%{search.Trim()}%";
        return query.Where(b => EF.Functions.ILike(b.TitleEn, term) || EF.Functions.ILike(b.TitleBn, term));
    }

    /// <summary>The reader's language; a post written in one language only is shown in that one.</summary>
    public static System.Linq.Expressions.Expression<Func<BlogPost, BlogListItemModel>> ListItem(bool bangla) => b => new BlogListItemModel
    {
        Id = b.Id, Slug = b.Slug, CoverImageUrl = b.CoverImageUrl, Category = b.Category, Branch = b.Branch,
        Title = (bangla ? b.TitleBn != "" : b.TitleEn == "") ? b.TitleBn : b.TitleEn,
        Summary = (bangla ? b.SummaryBn != "" : b.SummaryEn == "") ? b.SummaryBn : b.SummaryEn,
        Audience = b.Audience, Status = b.Status, PublishedAt = b.PublishedAt, ViewCount = b.ViewCount,
        CommentCount = b.Comments.Count(c => c.ParentId == null && c.Status == CommentStatus.Shown)
    };
}

public class GetBlogQuery : IRequest<BlogDetailModel>
{
    /// <summary>Id or slug.</summary>
    public string IdOrSlug { get; set; } = string.Empty;

    public class Handler : IRequestHandler<GetBlogQuery, BlogDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<BlogDetailModel> Handle(GetBlogQuery request, CancellationToken cancellationToken)
        {
            var isId = Guid.TryParse(request.IdOrSlug, out var id);
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var model = await _service.Context.BlogPosts.AsNoTracking()
                .Where(b => b.Status == BlogStatus.Published && (isId ? b.Id == id : b.Slug == request.IdOrSlug))
                .Select(b => new BlogDetailModel
                {
                    Id = b.Id, Slug = b.Slug, CoverImageUrl = b.CoverImageUrl, Category = b.Category, Branch = b.Branch,
                    Title = (bangla ? b.TitleBn != "" : b.TitleEn == "") ? b.TitleBn : b.TitleEn,
                    Summary = (bangla ? b.SummaryBn != "" : b.SummaryEn == "") ? b.SummaryBn : b.SummaryEn,
                    Content = (bangla ? b.ContentBn != "" : b.ContentEn == "") ? b.ContentBn : b.ContentEn,
                    Audience = b.Audience, Status = b.Status, PublishedAt = b.PublishedAt, ViewCount = b.ViewCount,
                    CommentCount = b.Comments.Count(c => c.ParentId == null && c.Status == CommentStatus.Shown),
                    AuthorName = _service.Context.UserProfiles.Where(u => u.Id == b.AuthorId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? "Organic Option"
                }).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.BlogNotFound);

            await _service.Context.BlogPosts.Where(b => b.Id == model.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.ViewCount, b => b.ViewCount + 1), cancellationToken);
            return model;
        }
    }
}

public class GetBlogForAdminQuery : IRequest<AdminBlogModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetBlogForAdminQuery, AdminBlogModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<AdminBlogModel> Handle(GetBlogForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.BlogPosts.AsNoTracking().Where(b => b.Id == request.Id).Select(b => new AdminBlogModel
            {
                Id = b.Id, Slug = b.Slug, TitleEn = b.TitleEn, TitleBn = b.TitleBn, SummaryEn = b.SummaryEn, SummaryBn = b.SummaryBn,
                ContentEn = b.ContentEn, ContentBn = b.ContentBn, CoverImageUrl = b.CoverImageUrl, Category = b.Category, Branch = b.Branch,
                Audience = b.Audience, Status = b.Status, PublishedAt = b.PublishedAt, ViewCount = b.ViewCount
            }).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.BlogNotFound);
    }
}

public class GetBlogsForAdminQuery : PagedRequest, IRequest<PagedResult<BlogListItemModel>>
{
    public BlogStatus? Status { get; set; }
    public BlogCategory? Category { get; set; }
    public BlogAudience? Audience { get; set; }

    public class Handler : IRequestHandler<GetBlogsForAdminQuery, PagedResult<BlogListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<BlogListItemModel>> Handle(GetBlogsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = BlogMap.Filter(_service.Context.BlogPosts.AsNoTracking(), request.Category, null, request.Audience, request.SearchValue);
            if (request.Status is { } s) query = query.Where(b => b.Status == s);
            return query.OrderByDescending(b => b.PublishedAt ?? b.CreatedDateTime).ThenBy(b => b.Id)
                .Select(BlogMap.ListItem(_service.CurrentLocale == Locales.Bangla)).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class UpsertBlogCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string SummaryEn { get; set; } = string.Empty;
    public string SummaryBn { get; set; } = string.Empty;
    public string ContentEn { get; set; } = string.Empty;
    public string ContentBn { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; } = BlogCategory.News;
    public AgriBranch? Branch { get; set; }
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public BlogStatus Status { get; set; } = BlogStatus.Draft;

    public class Handler : IRequestHandler<UpsertBlogCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertBlogCommand request, CancellationToken cancellationToken)
        {
            BlogPost blog;
            if (request.Id is { } id)
            {
                blog = await _service.Context.BlogPosts.FirstOrDefaultAsync(b => b.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.BlogNotFound);
            }
            else
            {
                var title = string.IsNullOrWhiteSpace(request.TitleEn) ? request.TitleBn : request.TitleEn;
                var slug = Slug.From(title);
                while (await _service.Context.BlogPosts.IgnoreQueryFilters().AnyAsync(b => b.Slug == slug, cancellationToken))
                    slug = $"{Slug.From(title)}-{Slug.RandomSuffix()}";
                blog = new BlogPost { Id = Guid.NewGuid(), Slug = slug, AuthorId = _service.CurrentUserId };
                _service.Context.BlogPosts.Add(blog);
            }

            blog.TitleEn = request.TitleEn.Trim();
            blog.TitleBn = request.TitleBn.Trim();
            blog.SummaryEn = request.SummaryEn.Trim();
            blog.SummaryBn = request.SummaryBn.Trim();
            blog.ContentEn = request.ContentEn.Trim();
            blog.ContentBn = request.ContentBn.Trim();
            blog.CoverImageUrl = request.CoverImageUrl;
            blog.Category = request.Category;
            blog.Branch = request.Branch;
            blog.Audience = request.Audience == BlogAudience.None ? BlogAudience.All : request.Audience;
            if (request.Status == BlogStatus.Published && blog.Status != BlogStatus.Published)
                blog.PublishedAt = DateTimeOffset.UtcNow;
            blog.Status = request.Status;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return blog.Id;
        }
    }
}

public class UpsertBlogCommandValidator : AbstractValidator<UpsertBlogCommand>
{
    public UpsertBlogCommandValidator()
    {
        RuleFor(x => x).Must(x => Complete(x.TitleEn, x.SummaryEn, x.ContentEn) || Complete(x.TitleBn, x.SummaryBn, x.ContentBn))
            .WithName(nameof(UpsertBlogCommand.TitleEn)).WithMessage(ErrorMessages.BlogNeedsText);
        RuleFor(x => x.TitleEn).NotNull().MaximumLength(250);
        RuleFor(x => x.TitleBn).NotNull().MaximumLength(250);
        RuleFor(x => x.SummaryEn).NotNull().MaximumLength(1000);
        RuleFor(x => x.SummaryBn).NotNull().MaximumLength(1000);
        RuleFor(x => x.ContentEn).NotNull().MaximumLength(200_000);
        RuleFor(x => x.ContentBn).NotNull().MaximumLength(200_000);
        RuleFor(x => x.CoverImageUrl).NotEmpty().WithMessage(ErrorMessages.BlogNeedsPicture).MaximumLength(1000);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }

    private static bool Complete(params string?[] texts) => texts.All(t => !string.IsNullOrWhiteSpace(t));
}

/// <summary>Stores a cover picture and returns its address; the post keeps it when it is saved.</summary>
public class UploadBlogCoverCommand : IRequest<string>
{
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<UploadBlogCoverCommand, string>
    {
        private readonly IPictureStorage _pictures;
        public Handler(IPictureStorage pictures) => _pictures = pictures;

        public async Task<string> Handle(UploadBlogCoverCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            return (await _pictures.SaveAsync(request.Content, "blog", cancellationToken)).Url;
        }
    }
}

public class DeleteBlogCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteBlogCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteBlogCommand request, CancellationToken cancellationToken)
        {
            var blog = await _service.Context.BlogPosts.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.BlogNotFound);
            _service.Context.BlogPosts.Remove(blog);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ daily market prices (BR-73)

public class MarketPriceModel
{
    public Guid Id { get; set; }
    public Guid? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductNameBn { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string? Market { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string? Note { get; set; }
}

public class GetMarketPricesQuery : IRequest<IReadOnlyList<MarketPriceModel>>
{
    /// <summary>Defaults to the latest date that has prices.</summary>
    public DateOnly? Date { get; set; }
    public Guid? CategoryId { get; set; }

    public class Handler : IRequestHandler<GetMarketPricesQuery, IReadOnlyList<MarketPriceModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<MarketPriceModel>> Handle(GetMarketPricesQuery request, CancellationToken cancellationToken)
        {
            var date = request.Date ?? await _service.Context.MarketPrices.AsNoTracking()
                .MaxAsync(m => (DateOnly?)m.EffectiveDate, cancellationToken) ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var query = _service.Context.MarketPrices.AsNoTracking().Where(m => m.EffectiveDate == date);
            if (request.CategoryId is { } c) query = query.Where(m => m.CategoryId == c);
            return await query.OrderBy(m => m.ProductName).ThenBy(m => m.Id)
                .Select(m => new MarketPriceModel
                {
                    Id = m.Id, CategoryId = m.CategoryId, CategoryName = m.Category != null ? m.Category.Name : null, ProductName = m.ProductName,
                    ProductNameBn = m.ProductNameBn, Unit = m.Unit, MinPrice = m.MinPrice, MaxPrice = m.MaxPrice, Market = m.Market,
                    EffectiveDate = m.EffectiveDate, Note = m.Note
                })
                .ToListAsync(cancellationToken);
        }
    }
}

public class UpsertMarketPriceCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public Guid? CategoryId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductNameBn { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string? Market { get; set; }
    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? Note { get; set; }

    public class Handler : IRequestHandler<UpsertMarketPriceCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertMarketPriceCommand request, CancellationToken cancellationToken)
        {
            MarketPrice price;
            if (request.Id is { } id)
                price = await _service.Context.MarketPrices.FirstOrDefaultAsync(m => m.Id == id, cancellationToken) ?? throw new NotFoundException("Price not found.");
            else
            {
                price = new MarketPrice { Id = Guid.NewGuid() };
                _service.Context.MarketPrices.Add(price);
            }
            price.CategoryId = request.CategoryId;
            price.ProductName = request.ProductName.Trim();
            price.ProductNameBn = request.ProductNameBn?.Trim();
            price.Unit = request.Unit;
            price.MinPrice = request.MinPrice;
            price.MaxPrice = request.MaxPrice;
            price.Market = request.Market?.Trim();
            price.EffectiveDate = request.EffectiveDate;
            price.Note = request.Note?.Trim();
            await _service.Context.SaveChangesAsync(cancellationToken);
            return price.Id;
        }
    }
}

public class UpsertMarketPriceCommandValidator : AbstractValidator<UpsertMarketPriceCommand>
{
    public UpsertMarketPriceCommandValidator()
    {
        RuleFor(x => x.ProductName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ProductNameBn).MaximumLength(150);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice);
        RuleFor(x => x.Market).MaximumLength(150);
    }
}

/// <summary>Copies the latest day's price list to a new date (A18: "copy yesterday").</summary>
public class CopyMarketPricesCommand : IRequest<int>
{
    public DateOnly ToDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public class Handler : IRequestHandler<CopyMarketPricesCommand, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<int> Handle(CopyMarketPricesCommand request, CancellationToken cancellationToken)
        {
            if (await _service.Context.MarketPrices.AnyAsync(m => m.EffectiveDate == request.ToDate, cancellationToken))
                throw new BadRequestException("Prices already exist for this date.");
            var last = await _service.Context.MarketPrices.Where(m => m.EffectiveDate < request.ToDate)
                .MaxAsync(m => (DateOnly?)m.EffectiveDate, cancellationToken);
            if (last is null) return 0;
            var source = await _service.Context.MarketPrices.AsNoTracking().Where(m => m.EffectiveDate == last).ToListAsync(cancellationToken);
            foreach (var m in source)
                _service.Context.MarketPrices.Add(new MarketPrice
                {
                    Id = Guid.NewGuid(), CategoryId = m.CategoryId, ProductName = m.ProductName, ProductNameBn = m.ProductNameBn, Unit = m.Unit,
                    MinPrice = m.MinPrice, MaxPrice = m.MaxPrice, Market = m.Market, EffectiveDate = request.ToDate, Note = m.Note
                });
            await _service.Context.SaveChangesAsync(cancellationToken);
            return source.Count;
        }
    }
}

public class DeleteMarketPriceCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteMarketPriceCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteMarketPriceCommand request, CancellationToken cancellationToken)
        {
            var price = await _service.Context.MarketPrices.FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken) ?? throw new NotFoundException("Price not found.");
            _service.Context.MarketPrices.Remove(price);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ feedback

public class FeedbackModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Message { get; set; } = string.Empty;
    public FeedbackType Type { get; set; }
    public FeedbackStatus Status { get; set; }
    public Guid? OrderId { get; set; }
    public string? AdminResponse { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

public class CreateFeedbackCommand : IRequest<Guid>
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Subject { get; set; }
    public string Message { get; set; } = string.Empty;
    public FeedbackType Type { get; set; } = FeedbackType.General;
    public Guid? OrderId { get; set; }

    public class Handler : IRequestHandler<CreateFeedbackCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(CreateFeedbackCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserIdOrNull;
            var profile = userId is { } id ? await _service.Context.UserProfiles.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken) : null;
            var name = profile?.FullName ?? request.Name?.Trim();
            var email = profile?.Email ?? request.Email?.Trim();
            // A signed-in person with a phone number only gets the answer in the app.
            if (string.IsNullOrWhiteSpace(name) || email is null || (profile is null && email.Length == 0))
                throw new ValidationException(nameof(Email), "Name and email are required.");
            if (request.OrderId is { } orderId && !await _service.Context.Orders.AnyAsync(o => o.Id == orderId && o.CustomerId == userId, cancellationToken))
                throw new NotFoundException(ErrorMessages.OrderNotFound);

            var feedback = new Feedback
            {
                Id = Guid.NewGuid(), UserId = userId, Name = name, Email = email, Subject = request.Subject?.Trim(), Message = request.Message.Trim(),
                Type = request.Type, OrderId = request.OrderId, Status = FeedbackStatus.New, Locale = _service.CurrentLocale
            };
            _service.Context.Feedbacks.Add(feedback);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return feedback.Id;
        }
    }
}

public class CreateFeedbackCommandValidator : AbstractValidator<CreateFeedbackCommand>
{
    public CreateFeedbackCommandValidator()
    {
        RuleFor(x => x.Name).MaximumLength(150);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Subject).MaximumLength(250);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Type).IsInEnum();
    }
}

public class GetFeedbacksQuery : PagedRequest, IRequest<PagedResult<FeedbackModel>>
{
    public FeedbackStatus? Status { get; set; }
    public FeedbackType? Type { get; set; }

    public class Handler : IRequestHandler<GetFeedbacksQuery, PagedResult<FeedbackModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<FeedbackModel>> Handle(GetFeedbacksQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Feedbacks.AsNoTracking();
            if (request.Status is { } s) query = query.Where(f => f.Status == s);
            if (request.Type is { } t) query = query.Where(f => f.Type == t);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(f => EF.Functions.ILike(f.Name, term) || EF.Functions.ILike(f.Email, term)
                                         || EF.Functions.ILike(f.Subject!, term) || EF.Functions.ILike(f.Message, term));
            }
            return query.OrderByDescending(f => f.CreatedDateTime).ThenBy(f => f.Id)
                .Select(f => new FeedbackModel
                {
                    Id = f.Id, Name = f.Name, Email = f.Email, Subject = f.Subject, Message = f.Message, Type = f.Type, Status = f.Status,
                    OrderId = f.OrderId, AdminResponse = f.AdminResponse, CreatedDateTime = f.CreatedDateTime
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class RespondFeedbackCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public FeedbackStatus Status { get; set; } = FeedbackStatus.Resolved;
    public string? Response { get; set; }

    public class Handler : IRequestHandler<RespondFeedbackCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IEmailSender _email;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IEmailSender email, INotificationService notifications)
        {
            _service = service;
            _email = email;
            _notifications = notifications;
        }

        public async Task<bool> Handle(RespondFeedbackCommand request, CancellationToken cancellationToken)
        {
            var feedback = await _service.Context.Feedbacks.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.FeedbackNotFound);
            feedback.Status = request.Status;
            if (!string.IsNullOrWhiteSpace(request.Response))
            {
                feedback.AdminResponse = request.Response.Trim();
                feedback.RespondedBy = _service.CurrentUserId;
                feedback.RespondedAt = DateTimeOffset.UtcNow;
            }
            var byMail = feedback.Email.Length > 0;
            if (!string.IsNullOrWhiteSpace(request.Response) && !byMail && feedback.UserId is { } person)
                await _notifications.QueueAsync(new NotificationRequest(person, NotificationType.General, new object?[] { feedback.Subject ?? "Organic Option", feedback.AdminResponse }), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(request.Response) && byMail)
                await _email.SendAsync(EmailTemplates.FeedbackAnswer(feedback.Locale, feedback.Name, feedback.Subject, feedback.AdminResponse!) with { To = feedback.Email },
                    cancellationToken);
            return true;
        }
    }
}

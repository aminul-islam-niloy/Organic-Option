using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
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
    public BlogAudience Audience { get; set; }
    public BlogStatus Status { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int ViewCount { get; set; }
}

public class BlogDetailModel : BlogListItemModel
{
    public string Content { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
}

public class GetPublishedBlogsQuery : PagedRequest, IRequest<PagedResult<BlogListItemModel>>
{
    public BlogCategory? Category { get; set; }
    /// <summary>Which app is asking (filters by audience).</summary>
    public BlogAudience? Audience { get; set; }

    public class Handler : IRequestHandler<GetPublishedBlogsQuery, PagedResult<BlogListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<BlogListItemModel>> Handle(GetPublishedBlogsQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.BlogPosts.AsNoTracking().Where(b => b.Status == BlogStatus.Published);
            if (request.Category is { } c) query = query.Where(b => b.Category == c);
            if (request.Audience is { } a and not BlogAudience.None) query = query.Where(b => (b.Audience & a) != 0);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(b => EF.Functions.ILike(b.Title, $"%{request.SearchValue.Trim()}%"));
            return query.OrderByDescending(b => b.PublishedAt).ThenBy(b => b.Id).Select(BlogMap.ListItem).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

internal static class BlogMap
{
    public static readonly System.Linq.Expressions.Expression<Func<BlogPost, BlogListItemModel>> ListItem = b => new BlogListItemModel
    {
        Id = b.Id, Title = b.Title, Slug = b.Slug, Summary = b.Summary, CoverImageUrl = b.CoverImageUrl, Category = b.Category,
        Audience = b.Audience, Status = b.Status, PublishedAt = b.PublishedAt, ViewCount = b.ViewCount
    };
}

public class GetBlogQuery : IRequest<BlogDetailModel>
{
    /// <summary>Id or slug.</summary>
    public string IdOrSlug { get; set; } = string.Empty;
    public bool IncludeUnpublished { get; set; }

    public class Handler : IRequestHandler<GetBlogQuery, BlogDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<BlogDetailModel> Handle(GetBlogQuery request, CancellationToken cancellationToken)
        {
            var isId = Guid.TryParse(request.IdOrSlug, out var id);
            var query = _service.Context.BlogPosts.Where(b => isId ? b.Id == id : b.Slug == request.IdOrSlug);
            if (!(request.IncludeUnpublished && _service.IsAdmin)) query = query.Where(b => b.Status == BlogStatus.Published);

            var model = await query.AsNoTracking().Select(b => new BlogDetailModel
            {
                Id = b.Id, Title = b.Title, Slug = b.Slug, Summary = b.Summary, Content = b.Content, CoverImageUrl = b.CoverImageUrl,
                Category = b.Category, Audience = b.Audience, Status = b.Status, PublishedAt = b.PublishedAt, ViewCount = b.ViewCount,
                AuthorName = _service.Context.UserProfiles.Where(u => u.Id == b.AuthorId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? ""
            }).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.BlogNotFound);

            if (model.Status == BlogStatus.Published)
                await _service.Context.BlogPosts.Where(b => b.Id == model.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(b => b.ViewCount, b => b.ViewCount + 1), cancellationToken);
            return model;
        }
    }
}

public class GetBlogsForAdminQuery : PagedRequest, IRequest<PagedResult<BlogListItemModel>>
{
    public BlogStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetBlogsForAdminQuery, PagedResult<BlogListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<BlogListItemModel>> Handle(GetBlogsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.BlogPosts.AsNoTracking();
            if (request.Status is { } s) query = query.Where(b => b.Status == s);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(b => EF.Functions.ILike(b.Title, $"%{request.SearchValue.Trim()}%"));
            return query.OrderByDescending(b => b.CreatedDateTime).ThenBy(b => b.Id).Select(BlogMap.ListItem).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class UpsertBlogCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; } = BlogCategory.News;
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
                var slug = Slug.From(request.Title);
                while (await _service.Context.BlogPosts.IgnoreQueryFilters().AnyAsync(b => b.Slug == slug, cancellationToken))
                    slug = $"{Slug.From(request.Title)}-{Slug.RandomSuffix()}";
                blog = new BlogPost { Id = Guid.NewGuid(), Slug = slug, AuthorId = _service.CurrentUserId };
                _service.Context.BlogPosts.Add(blog);
            }

            blog.Title = request.Title.Trim();
            blog.Summary = request.Summary.Trim();
            blog.Content = request.Content;
            blog.CoverImageUrl = request.CoverImageUrl;
            blog.Category = request.Category;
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
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Summary).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(200_000);
        RuleFor(x => x.CoverImageUrl).MaximumLength(1000);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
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
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
                throw new ValidationException(nameof(Email), "Name and email are required.");
            if (request.OrderId is { } orderId && !await _service.Context.Orders.AnyAsync(o => o.Id == orderId && o.CustomerId == userId, cancellationToken))
                throw new NotFoundException(ErrorMessages.OrderNotFound);

            var feedback = new Feedback
            {
                Id = Guid.NewGuid(), UserId = userId, Name = name, Email = email, Subject = request.Subject?.Trim(), Message = request.Message.Trim(),
                Type = request.Type, OrderId = request.OrderId, Status = FeedbackStatus.New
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

        public Handler(ICoreService service, IEmailSender email)
        {
            _service = service;
            _email = email;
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
            await _service.Context.SaveChangesAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(request.Response))
                await _email.SendAsync(new EmailMessage(feedback.Email, $"Re: {feedback.Subject ?? "Your feedback"}",
                    $"<p>Dear {System.Net.WebUtility.HtmlEncode(feedback.Name)},</p><p>{System.Net.WebUtility.HtmlEncode(feedback.AdminResponse)}</p><p>Organic Option</p>"),
                    cancellationToken);
            return true;
        }
    }
}

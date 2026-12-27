using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ContentLogic;

// ------------------------------------------------------------------ comments on articles (BR-119)

public class BlogAnswerModel
{
    public Guid Id { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public class BlogCommentModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Written by the caller, who may delete it.</summary>
    public bool IsMine { get; set; }
    /// <summary>Only its writer sees it until an admin has looked at it.</summary>
    public bool IsWaiting { get; set; }
    /// <summary>Answers of the Organic Option team.</summary>
    public IReadOnlyList<BlogAnswerModel> Answers { get; set; } = Array.Empty<BlogAnswerModel>();
}

/// <summary>Comments of one article with the team's answers, the newest first.</summary>
public class GetBlogCommentsQuery : PagedRequest, IRequest<PagedResult<BlogCommentModel>>
{
    public Guid BlogId { get; set; }

    public class Handler : IRequestHandler<GetBlogCommentsQuery, PagedResult<BlogCommentModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<BlogCommentModel>> Handle(GetBlogCommentsQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserIdOrNull;
            return _service.Context.BlogComments.AsNoTracking()
                .Where(c => c.BlogId == request.BlogId && c.ParentId == null && (c.Status == CommentStatus.Shown || c.Status == CommentStatus.Waiting && me != null && c.UserId == me))
                .OrderByDescending(c => c.CreatedDateTime).ThenBy(c => c.Id)
                .Select(c => new BlogCommentModel
                {
                    Id = c.Id, Name = c.Name, Body = c.Body, CreatedAt = c.CreatedDateTime, IsMine = me != null && c.UserId == me, IsWaiting = c.Status == CommentStatus.Waiting,
                    Answers = c.Answers.OrderBy(a => a.CreatedDateTime).Select(a => new BlogAnswerModel { Id = a.Id, Body = a.Body, CreatedAt = a.CreatedDateTime }).ToList()
                }).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class AddBlogCommentResult
{
    public Guid Id { get; set; }
    /// <summary>True = an admin looks at it before others see it.</summary>
    public bool IsWaiting { get; set; }
}

/// <summary>
/// Anybody may comment. What a signed-in person writes is shown at once; a guest's comment and one with a banned word wait for an admin.
/// </summary>
public class AddBlogCommentCommand : IRequest<AddBlogCommentResult>
{
    public const int MaxPerDay = 20;
    public Guid BlogId { get; set; }
    public string Body { get; set; } = string.Empty;
    /// <summary>Guests only.</summary>
    public string? Name { get; set; }

    public class Handler : IRequestHandler<AddBlogCommentCommand, AddBlogCommentResult>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<AddBlogCommentResult> Handle(AddBlogCommentCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var profile = _service.CurrentUserIdOrNull is null ? null : await _service.GetActiveProfileAsync(cancellationToken);
            var name = profile?.FullName ?? (string.IsNullOrWhiteSpace(request.Name) ? throw new ValidationException(nameof(request.Name), ErrorMessages.SupportNameRequired) : request.Name.Trim());
            var blog = await context.BlogPosts.AsNoTracking().Where(b => b.Id == request.BlogId && b.Status == BlogStatus.Published).Select(b => new { b.TitleEn, b.TitleBn }).FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.BlogNotFound);
            var since = DateTimeOffset.UtcNow.AddDays(-1);
            if (profile is not null && await context.BlogComments.CountAsync(c => c.UserId == profile.Id && c.CreatedDateTime > since, cancellationToken) >= MaxPerDay)
                throw new ConflictException(ErrorMessages.CommentTooMany);

            var body = request.Body.Trim();
            var flagged = ProductModeration.FindBannedTerms((await _settings.GetAsync(cancellationToken)).CatalogBannedTerms, body, name);
            var comment = new BlogComment
            {
                Id = Guid.NewGuid(), BlogId = request.BlogId, UserId = profile?.Id, Name = name, Body = body, FlaggedTerms = flagged,
                Status = profile is null || flagged is not null ? CommentStatus.Waiting : CommentStatus.Shown
            };
            context.BlogComments.Add(comment);
            await _notifications.QueueForAdminsAsync(NotificationType.CommentNew, new object?[] { name, blog.TitleEn.Length > 0 ? blog.TitleEn : blog.TitleBn }, "/content?tab=comments",
                nameof(BlogComment), comment.Id, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return new AddBlogCommentResult { Id = comment.Id, IsWaiting = comment.Status == CommentStatus.Waiting };
        }
    }
}

public class AddBlogCommentCommandValidator : AbstractValidator<AddBlogCommentCommand>
{
    public AddBlogCommentCommandValidator()
    {
        RuleFor(x => x.BlogId).NotEmpty();
        RuleFor(x => x.Body).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Name).MaximumLength(100);
    }
}

public class DeleteMyBlogCommentCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteMyBlogCommentCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteMyBlogCommentCommand request, CancellationToken cancellationToken)
        {
            var comment = await _service.Context.BlogComments.FirstOrDefaultAsync(c => c.Id == request.Id && c.UserId == _service.CurrentUserId && c.ParentId == null, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.CommentNotFound);
            _service.Context.BlogComments.Remove(comment);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ admin

public class AdminBlogCommentModel : BlogCommentModel
{
    public Guid BlogId { get; set; }
    public string BlogTitle { get; set; } = string.Empty;
    public string BlogSlug { get; set; } = string.Empty;
    /// <summary>Null = written by a guest, who gets no message about the answer.</summary>
    public Guid? UserId { get; set; }
    public CommentStatus Status { get; set; }
    public string? FlaggedTerms { get; set; }
}

public class GetBlogCommentsForAdminQuery : PagedRequest, IRequest<PagedResult<AdminBlogCommentModel>>
{
    public CommentStatus? Status { get; set; }
    public Guid? BlogId { get; set; }
    /// <summary>Only those without an answer of the team.</summary>
    public bool NotAnswered { get; set; }

    public class Handler : IRequestHandler<GetBlogCommentsForAdminQuery, PagedResult<AdminBlogCommentModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminBlogCommentModel>> Handle(GetBlogCommentsForAdminQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var query = _service.Context.BlogComments.AsNoTracking().Where(c => c.ParentId == null);
            if (request.Status is { } status) query = query.Where(c => c.Status == status);
            if (request.BlogId is { } blogId) query = query.Where(c => c.BlogId == blogId);
            if (request.NotAnswered) query = query.Where(c => c.Status != CommentStatus.Hidden && !c.Answers.Any());
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(c => EF.Functions.ILike(c.Body, term) || EF.Functions.ILike(c.Name, term));
            }
            return query.OrderByDescending(c => c.CreatedDateTime).ThenBy(c => c.Id).Select(c => new AdminBlogCommentModel
            {
                Id = c.Id, Name = c.Name, Body = c.Body, CreatedAt = c.CreatedDateTime, IsWaiting = c.Status == CommentStatus.Waiting, Status = c.Status, FlaggedTerms = c.FlaggedTerms, UserId = c.UserId,
                BlogId = c.BlogId, BlogSlug = c.Blog!.Slug, BlogTitle = (bangla ? c.Blog.TitleBn != "" : c.Blog.TitleEn == "") ? c.Blog.TitleBn : c.Blog.TitleEn,
                Answers = c.Answers.OrderBy(a => a.CreatedDateTime).Select(a => new BlogAnswerModel { Id = a.Id, Body = a.Body, CreatedAt = a.CreatedDateTime }).ToList()
            }).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>The team answers under its own name "Organic Option". A comment that waited is shown with the answer.</summary>
public class AnswerBlogCommentCommand : IRequest<Guid>
{
    public Guid Id { get; set; }
    public string Body { get; set; } = string.Empty;

    public class Handler : IRequestHandler<AnswerBlogCommentCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(AnswerBlogCommentCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var comment = await context.BlogComments.Include(c => c.Blog).FirstOrDefaultAsync(c => c.Id == request.Id && c.ParentId == null, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.CommentNotFound);
            comment.Status = CommentStatus.Shown;
            var answer = new BlogComment
            {
                Id = Guid.NewGuid(), BlogId = comment.BlogId, ParentId = comment.Id, UserId = _service.CurrentUserId, Name = "Organic Option", Body = request.Body.Trim(), Status = CommentStatus.Shown
            };
            context.BlogComments.Add(answer);
            if (comment.UserId is { } writer)
                await _notifications.QueueAsync(new NotificationRequest(writer, NotificationType.CommentAnswered,
                    new object?[] { comment.Blog!.TitleEn.Length > 0 ? comment.Blog.TitleEn : comment.Blog.TitleBn }, $"/hub/{comment.Blog.Slug}", nameof(BlogComment), comment.Id), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return answer.Id;
        }
    }
}

public class AnswerBlogCommentCommandValidator : AbstractValidator<AnswerBlogCommentCommand>
{
    public AnswerBlogCommentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Body).NotEmpty().MaximumLength(2000);
    }
}

/// <summary>Shows or hides a comment, or deletes a comment or an answer.</summary>
public class ModerateBlogCommentCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool Show { get; set; }
    public bool Delete { get; set; }

    public class Handler : IRequestHandler<ModerateBlogCommentCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ModerateBlogCommentCommand request, CancellationToken cancellationToken)
        {
            var comment = await _service.Context.BlogComments.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.CommentNotFound);
            if (request.Delete) _service.Context.BlogComments.Remove(comment);
            else comment.Status = request.Show ? CommentStatus.Shown : CommentStatus.Hidden;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

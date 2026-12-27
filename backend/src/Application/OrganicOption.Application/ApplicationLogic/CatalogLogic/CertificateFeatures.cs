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

namespace OrganicOption.Application.ApplicationLogic.CatalogLogic;

// ------------------------------------------------------------------ models (BR-116)

/// <summary>A verified certificate as customers see it.</summary>
public class CertificateCardModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Issuer { get; set; }
    public string? Number { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public string? FileUrl { get; set; }
    /// <summary>Page of the issuer; the apps show it as a QR code too.</summary>
    public string? LinkUrl { get; set; }
    /// <summary>True = for everything the shop sells.</summary>
    public bool IsForShop { get; set; }
}

public class CertificateModel : CertificateCardModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public Guid? ProductId { get; set; }
    public string? ProductName { get; set; }
    public CertificateStatus Status { get; set; }
    /// <summary>Verified, but its last day is over: customers do not see it any more.</summary>
    public bool IsOver { get; set; }
    public string? ReviewNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTimeOffset ChangedAt { get; set; }
    /// <summary>Goes back with the decision (<see cref="ProfileLogic.SeenVersion"/>).</summary>
    public string Version => ProfileLogic.SeenVersion.Of(ChangedAt);
}

internal static class Certificates
{
    /// <summary>What customers may see: checked by an admin and not over.</summary>
    public static IQueryable<Certificate> Shown(this IQueryable<Certificate> certificates)
    {
        var today = BangladeshTime.Today;
        return certificates.Where(c => c.Status == CertificateStatus.Approved && (c.ValidUntil == null || c.ValidUntil >= today));
    }

    /// <summary>A certificate without a file and without a link shows nothing, so nobody has to check it.</summary>
    public static IQueryable<Certificate> ToCheck(this IQueryable<Certificate> certificates) =>
        certificates.Where(c => c.Status == CertificateStatus.Pending && (c.FileUrl != null || c.LinkUrl != null));

    public static Task<List<CertificateCardModel>> CardsAsync(ICoreDbContext context, Guid shopId, Guid? productId, CancellationToken cancellationToken) =>
        context.Certificates.AsNoTracking().Shown().Where(c => c.ShopId == shopId && (c.ProductId == null || c.ProductId == productId))
            .OrderBy(c => c.ProductId == null).ThenBy(c => c.Title).ThenBy(c => c.Id).Take(12)
            .Select(c => new CertificateCardModel
            {
                Id = c.Id, Title = c.Title, Issuer = c.Issuer, Number = c.Number, ValidUntil = c.ValidUntil, FileUrl = c.FileUrl, LinkUrl = c.LinkUrl, IsForShop = c.ProductId == null
            }).ToListAsync(cancellationToken);

    public static IQueryable<CertificateModel> ToModels(this IQueryable<Certificate> certificates)
    {
        var today = BangladeshTime.Today;
        return certificates.Select(c => new CertificateModel
        {
            Id = c.Id, Title = c.Title, Issuer = c.Issuer, Number = c.Number, ValidUntil = c.ValidUntil, FileUrl = c.FileUrl, LinkUrl = c.LinkUrl, IsForShop = c.ProductId == null,
            ShopId = c.ShopId, ShopName = c.Shop!.Name, ProductId = c.ProductId, ProductName = c.Product == null ? null : c.Product.Name, Status = c.Status,
            IsOver = c.Status == CertificateStatus.Approved && c.ValidUntil != null && c.ValidUntil < today, ReviewNote = c.ReviewNote, CreatedAt = c.CreatedDateTime, ReviewedAt = c.ReviewedAt,
            ChangedAt = c.LastModifiedDateTime ?? c.CreatedDateTime
        });
    }

    public static bool IsWebAddress(string? link) =>
        Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && uri.Host.Contains('.');
}

// ------------------------------------------------------------------ farmer

public class GetMyCertificatesQuery : IRequest<IReadOnlyList<CertificateModel>>
{
    /// <summary>Only those of this product and those of the whole shop; null = all.</summary>
    public Guid? ProductId { get; set; }

    public class Handler : IRequestHandler<GetMyCertificatesQuery, IReadOnlyList<CertificateModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<CertificateModel>> Handle(GetMyCertificatesQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await _service.Context.Certificates.AsNoTracking().Where(c => c.ShopId == shop.Id && (request.ProductId == null || c.ProductId == null || c.ProductId == request.ProductId))
                .OrderBy(c => c.ProductId == null).ThenByDescending(c => c.CreatedDateTime).ThenBy(c => c.Id).Take(200).ToModels().ToListAsync(cancellationToken);
        }
    }
}

/// <summary>The farmer adds or corrects a certificate. Every change is checked again before customers see it.</summary>
public class SaveMyCertificateCommand : IRequest<Guid>
{
    public const int MaxPerShop = 50;
    public Guid? Id { get; set; }
    /// <summary>Null = for the whole shop.</summary>
    public Guid? ProductId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Issuer { get; set; }
    public string? Number { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public string? LinkUrl { get; set; }

    public class Handler : IRequestHandler<SaveMyCertificateCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(SaveMyCertificateCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var context = _service.Context;
            if (request.ProductId is { } productId && !await context.Products.AnyAsync(p => p.Id == productId && p.ShopId == shop.Id, cancellationToken))
                throw new NotFoundException(ErrorMessages.ProductNotFound);
            Certificate certificate;
            if (request.Id is { } id)
                certificate = await context.Certificates.FirstOrDefaultAsync(c => c.Id == id && c.ShopId == shop.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.CertificateNotFound);
            else
            {
                if (await context.Certificates.CountAsync(c => c.ShopId == shop.Id, cancellationToken) >= MaxPerShop) throw new BadRequestException(ErrorMessages.CertificateTooMany);
                context.Certificates.Add(certificate = new Certificate { Id = Guid.NewGuid(), ShopId = shop.Id });
            }

            static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            certificate.ProductId = request.ProductId;
            certificate.Title = request.Title.Trim();
            certificate.Issuer = Text(request.Issuer);
            certificate.Number = Text(request.Number);
            certificate.ValidUntil = request.ValidUntil;
            certificate.LinkUrl = Text(request.LinkUrl);
            CheckAgain(certificate);
            // With a file the message comes with the file, so the admins hear it once.
            if (certificate.LinkUrl is not null && certificate.FileUrl is null) await TellAdminsAsync(_notifications, shop, certificate, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return certificate.Id;
        }
    }

    internal static void CheckAgain(Certificate certificate) =>
        (certificate.Status, certificate.ReviewNote, certificate.ReviewedAt, certificate.ReviewedBy) = (CertificateStatus.Pending, null, null, null);

    internal static Task TellAdminsAsync(INotificationService notifications, Shop shop, Certificate certificate, CancellationToken cancellationToken) =>
        notifications.QueueForAdminsAsync(NotificationType.CertificateToCheck, new object?[] { shop.Name, certificate.Title }, "/verification?tab=certificates",
            nameof(Certificate), certificate.Id, cancellationToken);
}

public class SaveMyCertificateCommandValidator : AbstractValidator<SaveMyCertificateCommand>
{
    public SaveMyCertificateCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Issuer).MaximumLength(150);
        RuleFor(x => x.Number).MaximumLength(100);
        RuleFor(x => x.LinkUrl).MaximumLength(1000).Must(Certificates.IsWebAddress).When(x => !string.IsNullOrWhiteSpace(x.LinkUrl)).WithMessage(ErrorMessages.CertificateLink);
        RuleFor(x => x.ValidUntil).Must(d => d >= BangladeshTime.Today).When(x => x.ValidUntil is not null).WithMessage(ErrorMessages.CertificateOver);
    }
}

/// <summary>Picture or PDF of a certificate.</summary>
public class SetMyCertificateFileCommand : IRequest<string>
{
    public Guid Id { get; set; }
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SetMyCertificateFileCommand, string>
    {
        private readonly ICoreService _service;
        private readonly IFileStorage _files;
        private readonly IPictureStorage _pictures;
        private readonly IFileScanner _scanner;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IFileStorage files, IPictureStorage pictures, IFileScanner scanner, INotificationService notifications)
        {
            _service = service;
            _files = files;
            _pictures = pictures;
            _scanner = scanner;
            _notifications = notifications;
        }

        public async Task<string> Handle(SetMyCertificateFileCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImageOrPdf(request.ContentType, request.Content);
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var certificate = await _service.Context.Certificates.FirstOrDefaultAsync(c => c.Id == request.Id && c.ShopId == shop.Id, cancellationToken)
                              ?? throw new NotFoundException(ErrorMessages.CertificateNotFound);
            var folder = $"certificates/{certificate.Id}";
            StoredFile stored;
            if (string.Equals(request.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                await FileRules.EnsureSafePdfAsync(request.Content, _scanner, cancellationToken);
                stored = await _files.SaveAsync(request.Content, request.FileName, request.ContentType, folder, cancellationToken);
            }
            else stored = await _pictures.SaveSingleAsync(request.Content, folder, cancellationToken);
            var old = certificate.FileUrl;
            certificate.FileUrl = stored.Url;
            SaveMyCertificateCommand.CheckAgain(certificate);
            await SaveMyCertificateCommand.TellAdminsAsync(_notifications, shop, certificate, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            if (!string.IsNullOrEmpty(old)) await _files.DeleteAsync(old, cancellationToken);
            return stored.Url;
        }
    }
}

public class DeleteMyCertificateCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteMyCertificateCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteMyCertificateCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var certificate = await _service.Context.Certificates.FirstOrDefaultAsync(c => c.Id == request.Id && c.ShopId == shop.Id, cancellationToken)
                              ?? throw new NotFoundException(ErrorMessages.CertificateNotFound);
            _service.Context.Certificates.Remove(certificate); // soft delete: what an admin checked stays known
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ admin

/// <summary>Certificates by status, the oldest first while they wait; search by title, issuer, shop or product.</summary>
public class GetCertificatesForAdminQuery : PagedRequest, IRequest<PagedResult<CertificateModel>>
{
    public CertificateStatus? Status { get; set; } = CertificateStatus.Pending;

    public class Handler : IRequestHandler<GetCertificatesForAdminQuery, PagedResult<CertificateModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<CertificateModel>> Handle(GetCertificatesForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Certificates.AsNoTracking();
            if (request.Status == CertificateStatus.Pending) query = query.ToCheck();
            else if (request.Status is { } status) query = query.Where(c => c.Status == status);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(c => EF.Functions.ILike(c.Title, term) || EF.Functions.ILike(c.Issuer ?? "", term) || EF.Functions.ILike(c.Shop!.Name, term)
                                         || c.Product != null && EF.Functions.ILike(c.Product.Name, term));
            }
            return (request.Status == CertificateStatus.Pending ? query.OrderBy(c => c.CreatedDateTime) : query.OrderByDescending(c => c.ReviewedAt ?? c.CreatedDateTime)).ThenBy(c => c.Id)
                .ToModels().ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class ReviewCertificateCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool Approve { get; set; }
    /// <summary>Needed for "no": the farmer reads it.</summary>
    public string? Note { get; set; }
    /// <summary><see cref="CertificateModel.Version"/> of what the admin saw.</summary>
    public string Version { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReviewCertificateCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ReviewCertificateCommand request, CancellationToken cancellationToken)
        {
            var certificate = await _service.Context.Certificates.Include(c => c.Shop).FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                              ?? throw new NotFoundException(ErrorMessages.CertificateNotFound);
            ProfileLogic.SeenVersion.Ensure(request.Version, certificate);
            var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            (certificate.Status, certificate.ReviewNote) = (request.Approve ? CertificateStatus.Approved : CertificateStatus.Rejected, note);
            (certificate.ReviewedAt, certificate.ReviewedBy) = (DateTimeOffset.UtcNow, _service.CurrentUserId);
            await _notifications.QueueAsync(new NotificationRequest(certificate.Shop!.OwnerUserId, request.Approve ? NotificationType.CertificateApproved : NotificationType.CertificateRejected,
                new object?[] { certificate.Title, note }, "/certificates", nameof(Certificate), certificate.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class ReviewCertificateCommandValidator : AbstractValidator<ReviewCertificateCommand>
{
    public ReviewCertificateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Version).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("A reason is required.");
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

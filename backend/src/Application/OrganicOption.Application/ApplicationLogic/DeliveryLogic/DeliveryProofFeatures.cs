using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>BR-102: code, photo, time and place of one hand-over. The photo itself comes from <c>DeliveryProof/Photo/{id}</c>.</summary>
public class DeliveryProofModel
{
    public Guid Id { get; set; }
    public DeliveryProofStage Stage { get; set; }
    public string RiderName { get; set; } = string.Empty;
    /// <summary>When it happened by the rider's phone.</summary>
    public DateTimeOffset HappenedAt { get; set; }
    /// <summary>When the server heard of it.</summary>
    public DateTimeOffset ReceivedAt { get; set; }
    /// <summary>The phone had no internet at that moment.</summary>
    public bool WasOffline { get; set; }
    /// <summary>False = it did not count: the order was cancelled or given to somebody else before the news came.</summary>
    public bool Confirmed { get; set; }
    public bool CodeWasRight { get; set; }
    /// <summary>The customer confirmed with the rider's code; else the rider confirmed.</summary>
    public bool ByCustomer { get; set; }
    /// <summary>What was typed; only for admins.</summary>
    public string? Code { get; set; }
    public decimal? CashCollected { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    /// <summary>The photo can be opened now.</summary>
    public bool PhotoAvailable { get; set; }
    /// <summary>The rider's phone has a photo that did not arrive yet.</summary>
    public bool PhotoMissing { get; set; }
    public DateTimeOffset? PhotoAt { get; set; }
    /// <summary>Why an admin should look at it; null = nothing to look at. Only for admins.</summary>
    public ProofCheckReason? CheckReason { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    /// <summary>No admin had to look: the customer confirmed the goods.</summary>
    public bool CheckedByCustomer { get; set; }
    public string? CheckNote { get; set; }
}

/// <summary>What a confirmation needs and what it means (BR-102). The shop's own delivery has its own rule: always the code (BR-105).</summary>
public static class ProofRules
{
    /// <summary>Wrong codes in a row until typing stops, and for how long; a photo still works in that time.</summary>
    public const int MostWrongCodes = ConfirmShopDeliveryCommand.MostWrongCodes;
    public static readonly TimeSpan CodePause = ConfirmShopDeliveryCommand.CodePause;

    public enum Decision
    {
        /// <summary>Delivered: the customer's code.</summary>
        CodeRight,
        /// <summary>Delivered: this platform asks for nothing.</summary>
        NotNeeded,
        /// <summary>Delivered, an admin looks at the photo.</summary>
        PhotoOnly,
        /// <summary>Delivered, an admin looks at the photo; the code was wrong.</summary>
        WrongCodeWithPhoto,
        WrongCode,
        TooManyWrongCodes,
        NothingGiven
    }

    public static Decision Decide(DeliveryProofMode mode, string? typed, string rightCode, bool hasPhoto, bool blocked)
    {
        var code = typed?.Trim() ?? string.Empty;
        if (!blocked && code.Length > 0 && code == rightCode) return Decision.CodeRight;
        if (mode == DeliveryProofMode.None) return Decision.NotNeeded;
        if (mode == DeliveryProofMode.CodeOrPhoto && hasPhoto) return code.Length == 0 || blocked ? Decision.PhotoOnly : Decision.WrongCodeWithPhoto;
        return code.Length == 0 ? Decision.NothingGiven : blocked ? Decision.TooManyWrongCodes : Decision.WrongCode;
    }

    public static ProofCheckReason? CheckReason(Decision decision) => decision switch
    {
        Decision.PhotoOnly => ProofCheckReason.PhotoOnly,
        Decision.WrongCodeWithPhoto => ProofCheckReason.WrongCode,
        _ => null
    };

    /// <summary>What the rider reads when the goods cannot be confirmed; null = it is confirmed.</summary>
    public static string? Refusal(Decision decision, DeliveryProofMode mode) => decision switch
    {
        Decision.NothingGiven => mode == DeliveryProofMode.Code ? ErrorMessages.ProofCodeNeeded : ErrorMessages.ProofNeeded,
        Decision.WrongCode => mode == DeliveryProofMode.Code ? ErrorMessages.DeliveryCodeWrong : ErrorMessages.DeliveryCodeWrongTakePhoto,
        Decision.TooManyWrongCodes => ErrorMessages.DeliveryCodeBlocked,
        _ => null
    };

    /// <summary>The time a phone tells is only believed between two moments the server knows.</summary>
    public static DateTimeOffset Within(DateTimeOffset told, DateTimeOffset earliest, DateTimeOffset now) => told > now || earliest > now ? now : told < earliest ? earliest : told;
}

internal static class DeliveryProofs
{
    /// <summary>The proofs of an order, newest first. Code and check are only for admins; a customer sees only what counted.</summary>
    public static async Task<IReadOnlyList<DeliveryProofModel>> LoadAsync(ICoreDbContext context, Guid orderId, bool forAdmin, CancellationToken cancellationToken) =>
        await context.DeliveryProofs.AsNoTracking().Where(p => p.OrderId == orderId && (forAdmin || p.ConfirmedAt != null && p.Stage == DeliveryProofStage.HandOver))
            .OrderByDescending(p => p.ReceivedAt).ThenBy(p => p.Id)
            .Select(p => new DeliveryProofModel
            {
                Id = p.Id, Stage = p.Stage, RiderName = p.Rider!.User!.FirstName + " " + p.Rider.User.LastName, HappenedAt = p.HappenedAt, ReceivedAt = p.ReceivedAt,
                WasOffline = p.OperationId != null, Confirmed = p.ConfirmedAt != null, CodeWasRight = p.CodeWasRight, ByCustomer = p.ByCustomer, Code = forAdmin ? p.Code : null, CashCollected = p.CashCollected,
                Latitude = p.Location != null ? GeoSql.Latitude(p.Location) : null, Longitude = p.Location != null ? GeoSql.Longitude(p.Location) : null,
                PhotoAvailable = p.PhotoUrl != null, PhotoMissing = p.HasPhoto && p.PhotoUrl == null && p.PhotoDeletedAt == null, PhotoAt = p.PhotoAt,
                CheckReason = forAdmin ? p.CheckReason : null, CheckedAt = forAdmin ? p.CheckedAt : null, CheckedByCustomer = forAdmin && p.CheckedBy == p.Order!.CustomerId, CheckNote = forAdmin ? p.CheckNote : null
            })
            .ToListAsync(cancellationToken);

    /// <summary>Somebody should still look at it.</summary>
    public static readonly Expression<Func<DeliveryProof, bool>> ToCheck = p => p.CheckReason != null && p.CheckedAt == null;

    /// <summary>Delivered with a photo and not with a code (BR-102): the customer is asked to confirm the goods.</summary>
    public static readonly Expression<Func<DeliveryProof, bool>> WithPhotoOnly = p => p.Stage == DeliveryProofStage.HandOver && p.ConfirmedAt != null
                                                                                      && (p.CheckReason == ProofCheckReason.PhotoOnly || p.CheckReason == ProofCheckReason.WrongCode);

    /// <summary>The photo the rider already sent for this step, not used by a confirmation yet.</summary>
    public static Task<DeliveryProof?> WaitingAsync(ICoreDbContext context, Guid deliveryId, DeliveryProofStage stage, CancellationToken cancellationToken) =>
        context.DeliveryProofs.Where(p => p.DeliveryId == deliveryId && p.Stage == stage && p.ConfirmedAt == null && p.CheckReason == null)
            .OrderByDescending(p => p.ReceivedAt).FirstOrDefaultAsync(cancellationToken);
}

/// <summary>A picture as the phone sent it.</summary>
public sealed record PhotoUpload(Stream Content, string ContentType);

/// <summary>Private photos of a hand-over: the address in the storage never leaves the server.</summary>
public sealed class ProofPhotos
{
    public const string Folder = PrivateFolders.DeliveryProofs;
    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg", ["image/png"] = ".png", ["image/webp"] = ".webp"
    };
    private readonly ICoreService _service;
    private readonly IPictureStorage _pictures;
    private readonly IFileStorage _files;
    private readonly ITransactionRunner _transactions;

    public ProofPhotos(ICoreService service, IPictureStorage pictures, IFileStorage files, ITransactionRunner transactions)
    {
        _service = service;
        _pictures = pictures;
        _files = files;
        _transactions = transactions;
    }

    public static string ContentTypeOf(string url) => Extensions.FirstOrDefault(e => url.EndsWith(e.Value, StringComparison.OrdinalIgnoreCase)).Key ?? "image/jpeg";

    /// <summary>Stores the photo and puts it on the proof that <paramref name="find"/> loads (or makes) in the transaction. A second photo replaces the first.</summary>
    public async Task<Guid> SaveAsync(PhotoUpload photo, Func<CancellationToken, Task<DeliveryProof>> find, CancellationToken cancellationToken)
    {
        FileRules.EnsureImage(photo.ContentType, photo.Content);
        var file = await _pictures.SaveSingleAsync(photo.Content, Folder, cancellationToken);
        string? old = null;
        Guid id;
        try
        {
            id = await _transactions.RunAsync(async ct =>
            {
                var proof = await find(ct);
                old = proof.PhotoUrl;
                proof.HasPhoto = true;
                proof.PhotoUrl = file.Url;
                proof.PhotoAt = DateTimeOffset.UtcNow;
                proof.PhotoDeletedAt = null;
                await _service.Context.SaveChangesAsync(ct);
                return proof.Id;
            }, cancellationToken);
        }
        catch
        {
            await _files.DeleteAsync(file.Url, CancellationToken.None); // nobody would ever find it again
            throw;
        }
        if (old is not null) await _files.DeleteAsync(old, CancellationToken.None);
        return id;
    }
}

/// <summary>
/// Rider with internet: the photo of the goods at the door, before <see cref="ConfirmDeliveryCommand"/>. Sent again it replaces the
/// first one. The answer is the id of the proof.
/// </summary>
public class UploadDeliveryPhotoCommand : IRequest<Guid>
{
    public Guid DeliveryId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public PhotoUpload Photo { get; set; } = new(Stream.Null, string.Empty);

    public class Handler : IRequestHandler<UploadDeliveryPhotoCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly ProofPhotos _photos;

        public Handler(ICoreService service, ProofPhotos photos)
        {
            _service = service;
            _photos = photos;
        }

        public Task<Guid> Handle(UploadDeliveryPhotoCommand request, CancellationToken cancellationToken) =>
            _photos.SaveAsync(request.Photo, ct => FindAsync(request, ct), cancellationToken);

        private async Task<DeliveryProof> FindAsync(UploadDeliveryPhotoCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var orderId = await _service.Context.Deliveries.Where(d => d.Id == request.DeliveryId && d.RiderId == rider.Id).Select(d => (Guid?)d.OrderId).FirstOrDefaultAsync(cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            await HandOver.LockOrderAsync(_service.Context, orderId, cancellationToken);
            var status = await _service.Context.Deliveries.Where(d => d.Id == request.DeliveryId).Select(d => d.Status).FirstOrDefaultAsync(cancellationToken);
            if (status != DeliveryStatus.PickedUp)
                throw new BadRequestException(status == DeliveryStatus.Assigned ? ErrorMessages.DeliveryNotPickedUp : ErrorMessages.DeliveryClosed);

            var now = DateTimeOffset.UtcNow;
            var proof = await DeliveryProofs.WaitingAsync(_service.Context, request.DeliveryId, DeliveryProofStage.HandOver, cancellationToken);
            if (proof is null)
            {
                proof = new DeliveryProof { Id = Guid.NewGuid(), OrderId = orderId, DeliveryId = request.DeliveryId, RiderId = rider.Id, Stage = DeliveryProofStage.HandOver };
                _service.Context.DeliveryProofs.Add(proof);
            }
            proof.HappenedAt = proof.ReceivedAt = now;
            proof.Location = GeoPoints.CreateOrNull(request.Latitude, request.Longitude);
            return proof;
        }
    }
}

public class UploadDeliveryPhotoCommandValidator : AbstractValidator<UploadDeliveryPhotoCommand>
{
    public UploadDeliveryPhotoCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude is not null);
    }
}

public sealed record ProofPhotoFile(byte[] Content, string ContentType);

/// <summary>The photo itself, only for the customer of the order, the rider who took it, and admins.</summary>
public class GetProofPhotoQuery : IRequest<ProofPhotoFile>
{
    public Guid ProofId { get; set; }

    public class Handler : IRequestHandler<GetProofPhotoQuery, ProofPhotoFile>
    {
        private readonly ICoreService _service;
        private readonly IFileStorage _files;

        public Handler(ICoreService service, IFileStorage files)
        {
            _service = service;
            _files = files;
        }

        public async Task<ProofPhotoFile> Handle(GetProofPhotoQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserId;
            var admin = _service.IsAdmin;
            var url = await _service.Context.DeliveryProofs.AsNoTracking()
                          .Where(p => p.Id == request.ProofId && (admin || p.Order!.CustomerId == me || p.Rider!.UserId == me))
                          .Select(p => p.PhotoUrl).FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException(ErrorMessages.ProofNotFound);
            try
            {
                return new ProofPhotoFile(await _files.ReadAsync(url, cancellationToken), ProofPhotos.ContentTypeOf(url));
            }
            catch (FileNotFoundException)
            {
                throw new NotFoundException(ErrorMessages.ProofNotFound);
            }
        }
    }
}

/// <summary>An admin looked at a confirmation (photo instead of code, or too late). Moves no money and changes no order.</summary>
public class CheckDeliveryProofCommand : IRequest<bool>
{
    public Guid ProofId { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<CheckDeliveryProofCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(CheckDeliveryProofCommand request, CancellationToken cancellationToken)
        {
            var proof = await _service.Context.DeliveryProofs.FirstOrDefaultAsync(p => p.Id == request.ProofId && p.CheckReason != null, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.ProofNotFound);
            proof.CheckedAt ??= DateTimeOffset.UtcNow;
            proof.CheckedBy ??= _service.CurrentUserId;
            if (!string.IsNullOrWhiteSpace(request.Note)) proof.CheckNote = request.Note.Trim();
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class CheckDeliveryProofCommandValidator : AbstractValidator<CheckDeliveryProofCommand>
{
    public CheckDeliveryProofCommandValidator()
    {
        RuleFor(x => x.ProofId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

/// <summary>Worker: photos of a hand-over are deleted after <c>Delivery.ProofKeepDays</c>; code, time and place stay.</summary>
public class PurgeOldProofPhotosCommand : IRequest<int>
{
    public class Handler : IRequestHandler<PurgeOldProofPhotosCommand, int>
    {
        private const int AtOnce = 200;
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IFileStorage _files;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IPlatformSettings settings, IFileStorage files, ILogger<Handler> logger)
        {
            _service = service;
            _settings = settings;
            _files = files;
            _logger = logger;
        }

        public async Task<int> Handle(PurgeOldProofPhotosCommand request, CancellationToken cancellationToken)
        {
            var before = DateTimeOffset.UtcNow.AddDays(-(await _settings.GetAsync(cancellationToken)).DeliveryProofKeepDays);
            var old = await _service.Context.DeliveryProofs.Where(p => p.PhotoUrl != null && p.ReceivedAt < before)
                .OrderBy(p => p.ReceivedAt).Take(AtOnce).ToListAsync(cancellationToken);
            var deleted = 0;
            foreach (var proof in old)
            {
                try
                {
                    await _files.DeleteAsync(proof.PhotoUrl!, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "The photo of proof {ProofId} could not be deleted; the next run tries again", proof.Id);
                    continue;
                }
                proof.PhotoUrl = null;
                proof.PhotoDeletedAt = DateTimeOffset.UtcNow;
                deleted++;
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return deleted;
        }
    }
}

/// <summary>A hand-over as the rider tells it, at once or later from a phone that had no internet.</summary>
/// <param name="HappenedAt">Only for a late one: when the customer got the goods by the phone's clock.</param>
/// <param name="OperationId">Only for a late one (BR-101).</param>
/// <param name="ByCustomer">The customer typed the rider's code.</param>
public sealed record HandOverNews(Guid DeliveryId, string? Code, decimal? Cash, bool HasPhoto, Point? Location, DateTimeOffset? HappenedAt = null, Guid? OperationId = null,
    bool ByCustomer = false);

/// <param name="Refusal">Not delivered: what the rider reads.</param>
/// <param name="TooLate">Not delivered: the order was closed or given to somebody else before the news came. An admin looks at it.</param>
public sealed record HandOverAnswer(Guid OrderId, ProofRules.Decision? Decision, string? Refusal, ProofCheckReason? TooLate)
{
    public static HandOverAnswer Done(Guid orderId) => new(orderId, null, null, null);
}

/// <summary>
/// Confirms a delivery (BR-41, BR-102) and posts the money (BR-50), once. Used by the rider's confirmation with internet and by the
/// late one, so both follow the same rules. Must run inside <see cref="ITransactionRunner"/>.
/// </summary>
public sealed class DeliveryConfirmer
{
    private readonly ICoreService _service;
    private readonly IOrderWorkflow _workflow;
    private readonly IWalletLedger _ledger;
    private readonly INotificationService _notifications;
    private readonly IPlatformSettings _settings;
    private readonly IAgreements _agreements;

    public DeliveryConfirmer(ICoreService service, IOrderWorkflow workflow, IWalletLedger ledger, INotificationService notifications, IPlatformSettings settings, IAgreements agreements)
    {
        _service = service;
        _workflow = workflow;
        _ledger = ledger;
        _notifications = notifications;
        _settings = settings;
        _agreements = agreements;
    }

    public async Task<HandOverAnswer> ConfirmAsync(HandOverNews news, CancellationToken cancellationToken)
    {
        var context = _service.Context;
        var (rider, order, delivery) = await RiderDeliveries.LockMineAsync(_service, news.DeliveryId, cancellationToken);
        if (delivery?.Status == DeliveryStatus.Delivered) return HandOverAnswer.Done(order.Id); // told twice: the money moved already

        var now = DateTimeOffset.UtcNow;
        var late = news.OperationId is not null;
        if (await RiderDeliveries.WhyClosedAsync(context, order, delivery, cancellationToken) is { } closed)
        {
            if (!late) throw new BadRequestException(ErrorMessages.DeliveryClosed);
            var lost = NewProof(news, order.Id, rider.Id, now);
            lost.HappenedAt = news.HappenedAt is { } told && told < now ? told : now;
            lost.CodeWasRight = news.Code?.Trim() is { Length: > 0 } typed && typed == order.DeliveryOtp;
            lost.CheckReason = closed;
            await _notifications.QueueForAdminsAsync(NotificationType.DeliveryProofToCheck, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return new HandOverAnswer(order.Id, null, null, closed);
        }
        if (delivery!.Status != DeliveryStatus.PickedUp || order.Status != OrderStatus.OnDelivery)
            throw new BadRequestException(ErrorMessages.DeliveryNotPickedUp);

        // ---- code or photo
        var mode = (await _settings.GetAsync(cancellationToken)).DeliveryProofMode;
        var waiting = await DeliveryProofs.WaitingAsync(context, delivery.Id, DeliveryProofStage.HandOver, cancellationToken);
        if (delivery.WrongCodeAt < now - ProofRules.CodePause) delivery.WrongCodes = 0;
        var decision = ProofRules.Decide(mode, news.Code, order.DeliveryOtp, news.HasPhoto || waiting is not null, delivery.WrongCodes >= ProofRules.MostWrongCodes);
        if (ProofRules.Refusal(decision, mode) is { } refusal)
        {
            if (decision == ProofRules.Decision.WrongCode)
            {
                delivery.WrongCodes++;
                delivery.WrongCodeAt = now;
                await context.SaveChangesAsync(cancellationToken);
            }
            return new HandOverAnswer(order.Id, decision, refusal, null);
        }

        // The rider answers for the whole amount, so a different sum is a mistake and not a discount.
        if (order.PaymentMethod == PaymentMethod.CashOnDelivery && news.Cash is { } cash && cash != order.AmountDue)
            throw new ValidationException(nameof(ConfirmDeliveryCommand.CashCollected), ErrorMessages.CollectFullAmount(order.AmountDue));

        await CompleteAsync(rider, order, delivery, news, waiting, decision, now, cancellationToken);
        return new HandOverAnswer(order.Id, decision, null, null);
    }

    /// <summary>
    /// The one place where a rider's delivery becomes "delivered", whoever typed the code of the other. Rider and order are locked, the
    /// goods are on the way and the code or photo is checked.
    /// </summary>
    /// <param name="waiting">A photo the rider sent already.</param>
    internal async Task CompleteAsync(RiderProfile rider, Order order, Delivery delivery, HandOverNews news, DeliveryProof? waiting, ProofRules.Decision decision, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var context = _service.Context;
        var late = news.OperationId is not null;
        var at = late ? ProofRules.Within(news.HappenedAt ?? now, delivery.PickedUpAt ?? delivery.AssignedAt, now) : now;
        var actor = _service.CurrentUserId.ToString();
        delivery.Status = DeliveryStatus.Delivered;
        delivery.DeliveredAt = at;
        delivery.CashCollected = order.PaymentMethod == PaymentMethod.CashOnDelivery ? order.AmountDue : 0;
        delivery.WrongCodes = delivery.WrongRiderCodes = 0;
        rider.CompletedDeliveries++;
        if (late) order.DeliveryReportedAt = now; // the customer's time to complain starts now, not while nobody knew

        var proof = waiting ?? NewProof(news, order.Id, rider.Id, now);
        proof.OperationId = news.OperationId;
        proof.HappenedAt = at;
        proof.ReceivedAt = now;
        proof.ConfirmedAt = now;
        proof.ByCustomer = news.ByCustomer;
        proof.Code = CodeOf(news);
        proof.CodeWasRight = decision == ProofRules.Decision.CodeRight;
        proof.CashCollected = delivery.CashCollected;
        proof.HasPhoto = news.HasPhoto || proof.PhotoUrl is not null;
        proof.Location = news.Location ?? proof.Location;
        proof.CheckReason = ProofRules.CheckReason(decision);
        if (proof.CheckReason is not null && order.CustomerReceivedAt is not null) // the customer has said it already
        {
            proof.CheckedAt = now;
            proof.CheckedBy = order.CustomerId;
        }

        // ---- wallet postings (BR-50)
        var platform = await OrderCompletion.CompleteAsync(_service, _workflow, _ledger, _agreements, order, actor, at, cancellationToken);
        var notifications = new List<NotificationRequest>
        {
            new(order.CustomerId, NotificationType.OrderDelivered, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)
        };
        if (proof.CheckReason is not null && proof.CheckedAt is null)
            notifications.Add(new NotificationRequest(order.CustomerId, NotificationType.ConfirmGoodsReceived, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id));
        if (news.ByCustomer)
            notifications.Add(new NotificationRequest(rider.UserId, NotificationType.DeliveryConfirmedByCustomer, new object?[] { order.OrderNo, delivery.CashCollected }, "/wallet", nameof(Order), order.Id));
        notifications.AddRange(context.ShopOrders.Local.Where(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Delivered && !s.Shop!.IsHubShop).Select(s => // BR-107
            new NotificationRequest(s.Shop!.OwnerUserId, NotificationType.WalletCredited, new object?[] { s.FarmerEarning, order.OrderNo }, "/wallet", nameof(Order), order.Id)));

        var riderWallet = await _ledger.GetOrCreateAsync(rider.UserId, WalletOwnerType.Rider, cancellationToken);
        _ledger.Post(riderWallet, WalletTransactionType.DeliveryEarning, delivery.RiderEarning, 0, nameof(Delivery), delivery.Id, $"Delivery {order.OrderNo}", actor);
        if (delivery.CashCollected > 0)
            _ledger.Post(riderWallet, WalletTransactionType.CashCollected, 0, delivery.CashCollected, nameof(Delivery), delivery.Id, $"COD {order.OrderNo}", actor);
        var platformDeliveryShare = order.DeliveryCharge - delivery.RiderEarning;
        if (platformDeliveryShare > 0)
            _ledger.Post(platform, WalletTransactionType.DeliveryEarning, platformDeliveryShare, 0, nameof(Delivery), delivery.Id, $"Delivery share {order.OrderNo}", actor);

        await _notifications.QueueAsync(notifications, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string? CodeOf(HandOverNews news) => string.IsNullOrWhiteSpace(news.Code) ? null : news.Code.Trim();

    private DeliveryProof NewProof(HandOverNews news, Guid orderId, Guid riderId, DateTimeOffset now)
    {
        var proof = new DeliveryProof
        {
            Id = Guid.NewGuid(), OrderId = orderId, DeliveryId = news.DeliveryId, RiderId = riderId, Stage = DeliveryProofStage.HandOver, OperationId = news.OperationId,
            HappenedAt = now, ReceivedAt = now, Code = CodeOf(news), CashCollected = news.Cash, Location = news.Location, HasPhoto = news.HasPhoto
        };
        _service.Context.DeliveryProofs.Add(proof);
        return proof;
    }
}

internal static class RiderDeliveries
{
    /// <summary>
    /// The rider's delivery with rider and order locked, always in this order. The delivery is null when its row was removed for a
    /// new rider search (<see cref="PastDelivery"/>). Needs a transaction.
    /// </summary>
    public static async Task<(RiderProfile Rider, Order Order, Delivery? Delivery)> LockMineAsync(ICoreService service, Guid deliveryId, CancellationToken cancellationToken)
    {
        await LockRiderAsync(service, cancellationToken);
        var rider = await service.GetMyRiderAsync(cancellationToken, requireApproved: false);
        var orderId = await service.Context.Deliveries.Where(d => d.Id == deliveryId && d.RiderId == rider.Id).Select(d => (Guid?)d.OrderId).FirstOrDefaultAsync(cancellationToken)
                      ?? await service.Context.PastDeliveries.Where(d => d.Id == deliveryId && d.RiderId == rider.Id).Select(d => (Guid?)d.OrderId).FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
        await HandOver.LockOrderAsync(service.Context, orderId, cancellationToken);
        var order = await service.Context.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
        return (rider, order, await service.Context.Deliveries.FirstOrDefaultAsync(d => d.Id == deliveryId, cancellationToken));
    }

    public static Task LockRiderAsync(ICoreService service, CancellationToken cancellationToken)
    {
        var userId = service.CurrentUserId;
        return service.Context.Database.ExecuteSqlAsync($"SELECT 1 FROM delivery.\"RiderProfiles\" WHERE \"UserId\" = {userId} FOR UPDATE", cancellationToken);
    }

    /// <summary>Why the rider's news come too late; null = the delivery is still theirs.</summary>
    public static async Task<ProofCheckReason?> WhyClosedAsync(ICoreDbContext context, Order order, Delivery? delivery, CancellationToken cancellationToken)
    {
        if (order.Status == OrderStatus.Cancelled || delivery?.Status == DeliveryStatus.Cancelled) return ProofCheckReason.OrderCancelled;
        if (delivery is null) return await context.Deliveries.AnyAsync(d => d.OrderId == order.Id, cancellationToken) ? ProofCheckReason.OtherRider : ProofCheckReason.DeliveryClosed;
        return delivery.Status == DeliveryStatus.Failed ? ProofCheckReason.DeliveryClosed : null;
    }

    public static string TextOf(ProofCheckReason reason) => reason switch
    {
        ProofCheckReason.OrderCancelled => ErrorMessages.LateOrderCancelled,
        ProofCheckReason.OtherRider => ErrorMessages.LateOtherRider,
        _ => ErrorMessages.LateDeliveryClosed
    };
}

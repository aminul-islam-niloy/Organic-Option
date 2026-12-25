using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Localization;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.SyncLogic;

/// <summary>
/// BR-101: a phone sends the changes it made, oldest first. Every change runs in its own transaction and is answered, one that fails
/// does not stop the others. Only when the server itself has a problem the whole call fails (503): nothing is noted for the change that
/// was running, the phone keeps its list and sends it again later.
/// </summary>
public class PushSyncOperationsCommand : IRequest<IReadOnlyList<SyncOperationResultModel>>
{
    public const int MostOperations = 50;
    public string DeviceId { get; set; } = string.Empty;
    public IReadOnlyList<SyncOperationModel> Operations { get; set; } = Array.Empty<SyncOperationModel>();

    public class Handler : IRequestHandler<PushSyncOperationsCommand, IReadOnlyList<SyncOperationResultModel>>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IErrorMessageLocalizer _localizer;
        private readonly ILogger<Handler> _logger;
        private readonly SyncChanges _changes;

        public Handler(ICoreService service, ITransactionRunner transactions, IErrorMessageLocalizer localizer, IMediator mediator, IStockService stock, ILogger<Handler> logger)
        {
            _service = service;
            _transactions = transactions;
            _localizer = localizer;
            _logger = logger;
            _changes = new SyncChanges(service, mediator, stock);
        }

        public async Task<IReadOnlyList<SyncOperationResultModel>> Handle(PushSyncOperationsCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            if (!await _service.Context.UserProfiles.AnyAsync(u => u.Id == userId, cancellationToken)) throw new NotFoundException(ErrorMessages.ProfileNotFound);

            var answers = new List<SyncOperationResultModel>(request.Operations.Count);
            foreach (var operation in request.Operations)
            {
                try
                {
                    answers.Add(await AnswerAsync(request.DeviceId.Trim(), operation, cancellationToken));
                }
                catch (Exception ex) when (SyncErrors.IsTemporary(ex))
                {
                    // The next changes may build on this one (goods taken, then delivered), so they wait too.
                    _logger.LogWarning(ex, "Sync stopped at operation {OperationId} ({Kind}); the phone sends it again", operation.OperationId, operation.Kind);
                    throw new ServiceUnavailableException(ErrorMessages.TryAgain);
                }
            }
            return answers;
        }

        private async Task<SyncOperationResultModel> AnswerAsync(string deviceId, SyncOperationModel operation, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var occurredAt = operation.OccurredAt > now ? now : operation.OccurredAt.ToUniversalTime();
            string refusal;
            try
            {
                return await OnceAsync(deviceId, operation, occurredAt, ct => _changes.ApplyAsync(operation, occurredAt, ct), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && !SyncErrors.IsTemporary(ex))
            {
                if (SyncErrors.TextOf(ex) is { } text) refusal = text;
                else
                {
                    _logger.LogError(ex, "Sync operation {OperationId} ({Kind}) failed", operation.OperationId, operation.Kind);
                    refusal = ErrorMessages.SyncNotSaved; // else this one change would block the phone's list for ever
                }
            }
            // Everything the change did is rolled back; only the answer is noted.
            return await OnceAsync(deviceId, operation, occurredAt, _ => Task.FromResult(new SyncOutcome(SyncOperationStatus.Rejected, refusal, null)), cancellationToken);
        }

        /// <summary>Does the work unless this number was answered before. Two requests with the same number wait for each other.</summary>
        private Task<SyncOperationResultModel> OnceAsync(string deviceId, SyncOperationModel operation, DateTimeOffset occurredAt, Func<CancellationToken, Task<SyncOutcome>> work,
            CancellationToken cancellationToken) => _transactions.RunAsync(async ct =>
        {
            var context = _service.Context;
            await SyncLock.TakeAsync(context, operation.OperationId, ct);
            if (await context.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OperationId == operation.OperationId, ct) is { } first)
                return first.UserId == _service.CurrentUserId
                    ? new SyncOperationResultModel
                    {
                        OperationId = first.OperationId, Status = SyncOperationStatus.AlreadyApplied, FirstStatus = first.Status, Message = first.Message,
                        Current = first.Current is null ? null : JsonSerializer.Deserialize<JsonElement>(first.Current)
                    }
                    : new SyncOperationResultModel { OperationId = operation.OperationId, Status = SyncOperationStatus.Rejected, Message = Localize(ErrorMessages.SyncOtherAccount) };

            var outcome = await work(ct);
            var answer = new SyncOperationResultModel
            {
                OperationId = operation.OperationId, Status = outcome.Status, Message = outcome.Message is null ? null : Localize(outcome.Message), Current = SyncJson.Write(outcome.Current)
            };
            context.SyncOperations.Add(new SyncOperation
            {
                OperationId = operation.OperationId, UserId = _service.CurrentUserId, DeviceId = deviceId, Kind = operation.Kind, OccurredAt = occurredAt, ReceivedAt = DateTimeOffset.UtcNow,
                Status = outcome.Status, Message = answer.Message is { Length: > 1000 } text ? text[..1000] : answer.Message, Current = answer.Current?.GetRawText()
            });
            await context.SaveChangesAsync(ct);
            return answer;
        }, cancellationToken);

        private string Localize(string text) => _localizer.Localize(text, _service.CurrentLocale);
    }
}

public class PushSyncOperationsCommandValidator : AbstractValidator<PushSyncOperationsCommand>
{
    public PushSyncOperationsCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Operations).NotEmpty().Must(o => o is null || o.Count <= PushSyncOperationsCommand.MostOperations)
            .WithMessage($"At most {PushSyncOperationsCommand.MostOperations} changes at a time.");
        RuleForEach(x => x.Operations).ChildRules(o =>
        {
            o.RuleFor(x => x.OperationId).NotEmpty();
            o.RuleFor(x => x.Kind).IsInEnum();
        });
    }
}

internal static class SyncLock
{
    /// <summary>Whoever comes second with the same number waits until the first is done. Ends with the transaction.</summary>
    public static Task TakeAsync(ICoreDbContext context, Guid operationId, CancellationToken cancellationToken)
    {
        var key = $"sync:{operationId}";
        return context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }
}

internal static class SyncErrors
{
    /// <summary>The server or the database had a problem, or somebody else was quicker with a lock: the same change can work a moment later.</summary>
    public static bool IsTemporary(Exception ex)
    {
        if (ex is ConflictException { Message: ErrorMessages.TooBusy } or ServiceUnavailableException or DbUpdateConcurrencyException) return true;
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is RetryLimitExceededException or TimeoutException) return true;
            if (e is PostgresException postgres) return postgres.IsTransient || postgres.SqlState == PostgresErrorCodes.QueryCanceled;
            if (e is NpgsqlException) return true; // no connection
        }
        return false;
    }

    /// <summary>What a rule of the shop says to the person, never JSON; null = an error of the program.</summary>
    public static string? TextOf(Exception ex) => ex switch
    {
        ValidationException validation => validation.Failures.Values.SelectMany(f => f).FirstOrDefault() ?? ErrorMessages.SyncUnreadable,
        BadRequestException or NotFoundException or ConflictException or ForbiddenException or UnAuthorizedException => ex.Message,
        _ => null
    };
}

/// <summary>
/// A photo of a change, sent after the change itself: pictures of a product (several, one per call), the goods at the door, or the goods
/// taken (one). The same photo sent again, because the answer was lost, is answered as saved and changes nothing.
/// </summary>
public class AddSyncPhotoCommand : IRequest<bool>
{
    public Guid OperationId { get; set; }
    public PhotoUpload Photo { get; set; } = new(Stream.Null, string.Empty);

    public class Handler : IRequestHandler<AddSyncPhotoCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;
        private readonly ProofPhotos _proofs;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IMediator mediator, ProofPhotos proofs, ITransactionRunner transactions)
        {
            _service = service;
            _mediator = mediator;
            _proofs = proofs;
            _transactions = transactions;
        }

        public async Task<bool> Handle(AddSyncPhotoCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.Photo.ContentType, request.Photo.Content);
            using var copy = new MemoryStream(); // read twice: for the hash and for the storage (and again when the database asks for another try)
            await request.Photo.Content.CopyToAsync(copy, cancellationToken);
            var bytes = copy.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes));
            return await _transactions.RunAsync(ct => SaveAsync(request, bytes, hash, ct), cancellationToken);
        }

        private async Task<bool> SaveAsync(AddSyncPhotoCommand request, byte[] bytes, string hash, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            await SyncLock.TakeAsync(_service.Context, request.OperationId, cancellationToken); // photos of one change come one after the other
            var operation = await _service.Context.SyncOperations.FirstOrDefaultAsync(o => o.OperationId == request.OperationId && o.UserId == userId, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.SyncOperationNotFound);
            if (operation.Status == SyncOperationStatus.Rejected || operation.Current is null) throw new BadRequestException(ErrorMessages.SyncNoPhotoHere);
            if (operation.PhotoHashes.Contains(hash)) return true;

            // Saved together with the photo, so neither can exist without the other.
            operation.PhotoHashes = operation.PhotoHashes.Append(hash).ToArray();
            var current = JsonSerializer.Deserialize<JsonElement>(operation.Current);
            using var content = new MemoryStream(bytes, writable: false);
            switch (operation.Kind)
            {
                case SyncOperationKind.ProductCreate or SyncOperationKind.ProductUpdate:
                    await _mediator.Send(new AddMyProductImageCommand
                    {
                        ProductId = current.GetProperty("productId").GetGuid(), Content = content, FileName = "photo", ContentType = request.Photo.ContentType
                    }, cancellationToken);
                    break;
                case SyncOperationKind.DeliveryConfirm or SyncOperationKind.PickupConfirm:
                    var stage = operation.Kind == SyncOperationKind.PickupConfirm ? DeliveryProofStage.Pickup : DeliveryProofStage.HandOver;
                    var proof = await ProofAsync(operation, stage, current, cancellationToken);
                    // A proof keeps its first photo: nobody can exchange it later.
                    if (proof.PhotoUrl is null && proof.PhotoDeletedAt is null)
                        await _proofs.SaveAsync(new PhotoUpload(content, request.Photo.ContentType), _ => Task.FromResult(proof), cancellationToken);
                    break;
                default:
                    throw new BadRequestException(ErrorMessages.SyncNoPhotoHere);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }

        /// <summary>The proof this change made; a pickup, or a delivery that was confirmed before, gets one now.</summary>
        private async Task<DeliveryProof> ProofAsync(SyncOperation operation, DeliveryProofStage stage, JsonElement current, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            if (await context.DeliveryProofs.FirstOrDefaultAsync(p => p.OperationId == operation.OperationId, cancellationToken) is { } own) return own;
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var deliveryId = current.GetProperty("deliveryId").GetGuid();
            if (await context.DeliveryProofs.FirstOrDefaultAsync(p => p.DeliveryId == deliveryId && p.RiderId == rider.Id && p.Stage == stage && p.ConfirmedAt != null && p.PhotoUrl == null
                                                                     && p.PhotoDeletedAt == null, cancellationToken) is { } confirmed) return confirmed;
            var proof = new DeliveryProof
            {
                Id = Guid.NewGuid(), OrderId = current.GetProperty("orderId").GetGuid(), DeliveryId = deliveryId, RiderId = rider.Id, Stage = stage,
                OperationId = operation.OperationId, HappenedAt = operation.OccurredAt, ReceivedAt = DateTimeOffset.UtcNow, ConfirmedAt = operation.ReceivedAt
            };
            context.DeliveryProofs.Add(proof);
            return proof;
        }
    }
}

public class AddSyncPhotoCommandValidator : AbstractValidator<AddSyncPhotoCommand>
{
    public AddSyncPhotoCommandValidator() => RuleFor(x => x.OperationId).NotEmpty();
}

/// <summary>Worker: a phone that was offline for longer than this has other problems.</summary>
public class PurgeOldSyncOperationsCommand : IRequest<int>
{
    public const int KeepDays = 90;

    public class Handler : IRequestHandler<PurgeOldSyncOperationsCommand, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<int> Handle(PurgeOldSyncOperationsCommand request, CancellationToken cancellationToken)
        {
            var before = DateTimeOffset.UtcNow.AddDays(-KeepDays);
            return _service.Context.SyncOperations.Where(o => o.ReceivedAt < before).ExecuteDeleteAsync(cancellationToken);
        }
    }
}

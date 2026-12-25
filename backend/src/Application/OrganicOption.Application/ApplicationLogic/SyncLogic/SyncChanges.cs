using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.ApplicationLogic.SyncLogic;

internal sealed record SyncOutcome(SyncOperationStatus Status, string? Message, object? Current)
{
    public static SyncOutcome Applied(object? current, string? message = null) => new(SyncOperationStatus.Applied, message, current);
    public static SyncOutcome Of(LateNewsAnswer answer) => new(answer.Status, answer.Message, answer.Current);
}

/// <summary>
/// Does one change of a phone (BR-101) with the same commands the apps use when they have internet, so rules and rights are the
/// same. Runs inside the transaction of <see cref="PushSyncOperationsCommand"/>.
/// </summary>
internal sealed class SyncChanges
{
    private readonly ICoreService _service;
    private readonly IMediator _mediator;
    private readonly IStockService _stock;

    public SyncChanges(ICoreService service, IMediator mediator, IStockService stock)
    {
        _service = service;
        _mediator = mediator;
        _stock = stock;
    }

    private static string RoleOf(SyncOperationKind kind) => kind switch
    {
        SyncOperationKind.ProductCreate or SyncOperationKind.ProductUpdate or SyncOperationKind.ProductStock or SyncOperationKind.ProductDelete => AppRoles.Farmer,
        SyncOperationKind.PickupConfirm or SyncOperationKind.DeliveryConfirm or SyncOperationKind.DeliveryFailed => AppRoles.Rider,
        _ => AppRoles.Customer
    };

    /// <param name="occurredAt">Never in the future.</param>
    public async Task<SyncOutcome> ApplyAsync(SyncOperationModel operation, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!_service.CurrentUser.IsInRole(RoleOf(operation.Kind))) throw new ForbiddenException(ErrorMessages.SyncWrongApp);
        switch (operation.Kind)
        {
            case SyncOperationKind.ProductCreate:
                return await CreateProductAsync(operation, cancellationToken);
            case SyncOperationKind.ProductUpdate:
                return await UpdateProductAsync(SyncJson.Read<ProductUpdatePayload>(operation.Payload), cancellationToken);
            case SyncOperationKind.ProductStock:
                return await ChangeStockAsync(SyncJson.Read<ProductStockPayload>(operation.Payload), cancellationToken);
            case SyncOperationKind.ProductDelete:
                return await DeleteProductAsync(SyncJson.Read<ProductDeletePayload>(operation.Payload), cancellationToken);
            case SyncOperationKind.PickupConfirm:
                var pickup = SyncJson.Read<PickupConfirmPayload>(operation.Payload);
                return SyncOutcome.Of(await _mediator.Send(new TakeGoodsCommand
                {
                    DeliveryId = pickup.DeliveryId, ShopOrderIds = pickup.ShopOrderIds, HappenedAt = occurredAt, OperationId = operation.OperationId
                }, cancellationToken));
            case SyncOperationKind.DeliveryConfirm:
                var delivered = SyncJson.Read<DeliveryConfirmPayload>(operation.Payload);
                return SyncOutcome.Of(await _mediator.Send(new ConfirmDeliveryLateCommand
                {
                    DeliveryId = delivered.DeliveryId, Otp = delivered.Otp, CashCollected = delivered.CashCollected, Latitude = delivered.Latitude, Longitude = delivered.Longitude,
                    HasPhoto = delivered.HasPhoto, HappenedAt = occurredAt, OperationId = operation.OperationId
                }, cancellationToken));
            case SyncOperationKind.DeliveryFailed:
                var failed = SyncJson.Read<DeliveryFailedPayload>(operation.Payload);
                return SyncOutcome.Of(await _mediator.Send(new ReportDeliveryFailureLateCommand { DeliveryId = failed.DeliveryId, Reason = failed.Reason ?? string.Empty }, cancellationToken));
            case SyncOperationKind.OrderReceived:
                var received = SyncJson.Read<OrderReceivedPayload>(operation.Payload);
                var answer = await _mediator.Send(new ConfirmOrderReceivedLateCommand
                {
                    OrderId = received.OrderId, RiderCode = received.RiderCode, HappenedAt = occurredAt, OperationId = operation.OperationId
                }, cancellationToken);
                return new SyncOutcome(answer.Refusal is null ? SyncOperationStatus.Applied : SyncOperationStatus.Rejected, answer.Refusal, answer.Current);
            default:
                throw new BadRequestException(ErrorMessages.SyncUnreadable);
        }
    }

    private async Task<SyncOutcome> CreateProductAsync(SyncOperationModel operation, CancellationToken cancellationToken)
    {
        var product = SyncJson.Read<ProductCreatePayload>(operation.Payload).Product ?? throw new BadRequestException(ErrorMessages.SyncUnreadable);
        product.Id = null;
        product.NewId = operation.OperationId; // so the same product can never exist twice, whatever happens to the list of changes
        product.ExpiresAt = product.ExpiresAt.ToUniversalTime();
        product.HarvestedAt = product.HarvestedAt?.ToUniversalTime();
        return SyncOutcome.Applied(new SyncProductModel { ProductId = await _mediator.Send(product, cancellationToken) });
    }

    private async Task<SyncOutcome> UpdateProductAsync(ProductUpdatePayload change, CancellationToken cancellationToken)
    {
        var product = await LockMineAsync(change.ProductId, cancellationToken);
        if (product.IsDeleted) throw new BadRequestException(ErrorMessages.ProductDeletedMeanwhile);
        var save = ProductMerge.Of(product);
        var (changed, conflicts, values) = ProductMerge.Apply(save, change.Changes ?? Array.Empty<SyncFieldChange>());
        if (conflicts.Count > 0)
        {
            var priceAt = conflicts.Any(c => ProductMerge.IsPrice(c.Field))
                ? await _service.Context.ProductPriceHistories.Where(h => h.ProductId == product.Id).MaxAsync(h => (DateTimeOffset?)h.ChangedAt, cancellationToken)
                : null;
            var changedAt = product.LastModifiedDateTime ?? product.CreatedDateTime; // before this change is written
            foreach (var conflict in conflicts) conflict.ChangedAt = ProductMerge.IsPrice(conflict.Field) ? priceAt ?? changedAt : changedAt;
        }
        if (changed) await _mediator.Send(save, cancellationToken);
        return new SyncOutcome(conflicts.Count == 0 ? SyncOperationStatus.Applied : SyncOperationStatus.Conflict, conflicts.Count == 0 ? null : ErrorMessages.SyncProductConflict,
            new SyncProductUpdateModel { ProductId = product.Id, Fields = conflicts, Values = values });
    }

    /// <summary>The stock is told as a difference: what customers bought in the meantime stays counted. It stops at 0.</summary>
    private async Task<SyncOutcome> ChangeStockAsync(ProductStockPayload change, CancellationToken cancellationToken)
    {
        var product = await LockMineAsync(change.ProductId, cancellationToken);
        if (product.IsDeleted) throw new BadRequestException(ErrorMessages.ProductDeletedMeanwhile);
        var left = product.StockQuantity;
        var difference = Math.Max(Math.Round(change.Difference, 3), -left);
        if (difference != 0)
            await _mediator.Send(new AdjustMyProductStockCommand { ProductId = product.Id, QuantityChange = difference, Note = change.Note }, cancellationToken);
        return SyncOutcome.Applied(new SyncProductStockModel { ProductId = product.Id, StockQuantity = left + difference },
            left + Math.Round(change.Difference, 3) < 0 ? ErrorMessages.StockStoppedAtZero(left) : null);
    }

    private async Task<SyncOutcome> DeleteProductAsync(ProductDeletePayload change, CancellationToken cancellationToken)
    {
        var product = await LockMineAsync(change.ProductId, cancellationToken);
        if (!product.IsDeleted) await _mediator.Send(new DeleteMyProductCommand { ProductId = product.Id }, cancellationToken);
        return SyncOutcome.Applied(new SyncProductModel { ProductId = product.Id });
    }

    /// <summary>My product with its row locked, also when it was deleted on another phone.</summary>
    private async Task<Product> LockMineAsync(Guid productId, CancellationToken cancellationToken)
    {
        var shop = await _service.GetMyShopAsync(cancellationToken);
        await _stock.LockProductsAsync(new[] { productId }, cancellationToken);
        return await _service.Context.Products.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == productId && p.ShopId == shop.Id, cancellationToken)
               ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
    }
}

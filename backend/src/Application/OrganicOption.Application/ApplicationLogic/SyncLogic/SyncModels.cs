using System.Text.Json;
using System.Text.Json.Serialization;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.SyncLogic;

/// <summary>BR-101: one change a phone made, maybe without internet.</summary>
public class SyncOperationModel
{
    /// <summary>Made by the phone, once per change. Sending the same number again never does the change twice.</summary>
    public Guid OperationId { get; set; }
    public SyncOperationKind Kind { get; set; }
    /// <summary>When the person did it, by the phone's clock. A time in the future counts as now.</summary>
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>
    /// Depends on the kind: <c>product_create</c> { product }, <c>product_update</c> { productId, changes: [ { field, was, is } ] },
    /// <c>product_stock</c> { productId, difference, note }, <c>product_delete</c> { productId }, <c>pickup_confirm</c> { deliveryId, shopOrderIds },
    /// <c>delivery_confirm</c> { deliveryId, otp, cashCollected, latitude, longitude, hasPhoto }, <c>delivery_failed</c> { deliveryId, reason },
    /// <c>order_received</c> { orderId, riderCode }.
    /// </summary>
    public JsonElement Payload { get; set; }
}

public class SyncOperationResultModel
{
    public Guid OperationId { get; set; }
    public SyncOperationStatus Status { get; set; }
    /// <summary>For the person, in their language.</summary>
    public string? Message { get; set; }
    /// <summary>What the server has now; depends on the kind.</summary>
    public JsonElement? Current { get; set; }
    /// <summary>
    /// Only with <c>already_applied</c>: what the first answer was (<c>applied</c>, <c>conflict</c> or <c>rejected</c>), because the
    /// phone may never have got it. A rejected change is tried again with a new number.
    /// </summary>
    public SyncOperationStatus? FirstStatus { get; set; }
}

public class SyncFieldConflictModel
{
    public string Field { get; set; } = string.Empty;
    /// <summary>What the server has.</summary>
    public JsonElement? Server { get; set; }
    /// <summary>What the phone had before the change.</summary>
    public JsonElement? Was { get; set; }
    /// <summary>What the person wrote.</summary>
    public JsonElement? Is { get; set; }
    /// <summary>When the server's value was changed (for text fields: the last change of the product).</summary>
    public DateTimeOffset? ChangedAt { get; set; }
}

public class SyncProductModel
{
    public Guid ProductId { get; set; }
}

public class SyncProductUpdateModel : SyncProductModel
{
    /// <summary>The fields that were changed on both sides and are not written; empty = everything is done. Never empty with <c>conflict</c>.</summary>
    public IReadOnlyList<SyncFieldConflictModel> Fields { get; set; } = Array.Empty<SyncFieldConflictModel>();
    /// <summary>What the server has after this change, for every field that was sent: the new value, or with a conflict the server's own.</summary>
    public IReadOnlyDictionary<string, JsonElement?> Values { get; set; } = new Dictionary<string, JsonElement?>();
}

public class SyncProductStockModel : SyncProductModel
{
    public decimal StockQuantity { get; set; }
}

// ---- payloads

internal sealed record ProductCreatePayload(UpsertMyProductCommand? Product);
internal sealed record SyncFieldChange(string Field, JsonElement Was, JsonElement Is);
internal sealed record ProductUpdatePayload(Guid ProductId, IReadOnlyList<SyncFieldChange>? Changes);
internal sealed record ProductStockPayload(Guid ProductId, decimal Difference, string? Note);
internal sealed record ProductDeletePayload(Guid ProductId);
internal sealed record PickupConfirmPayload(Guid DeliveryId, IReadOnlyList<Guid>? ShopOrderIds);
internal sealed record DeliveryConfirmPayload(Guid DeliveryId, string? Otp, decimal? CashCollected, double? Latitude, double? Longitude, bool HasPhoto);
internal sealed record DeliveryFailedPayload(Guid DeliveryId, string? Reason);
internal sealed record OrderReceivedPayload(Guid OrderId, string? RiderCode);

/// <summary>The same JSON as the API: camelCase names, snake_case enum values.</summary>
internal static class SyncJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    public static T Read<T>(JsonElement json)
    {
        try
        {
            if (json.ValueKind == JsonValueKind.Object && json.Deserialize<T>(Options) is { } value) return value;
        }
        catch (JsonException)
        {
            // answered below
        }
        throw new BadRequestException(ErrorMessages.SyncUnreadable);
    }

    public static JsonElement? Write(object? value) => value is null ? null : JsonSerializer.SerializeToElement(value, value.GetType(), Options);

    /// <summary>A missing or null value is null.</summary>
    public static JsonElement? OrNull(JsonElement json) => json.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : json;
}

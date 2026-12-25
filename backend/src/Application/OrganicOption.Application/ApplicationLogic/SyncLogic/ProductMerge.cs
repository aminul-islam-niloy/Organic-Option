using System.Text.Json;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.SyncLogic;

internal enum FieldDecision { Set, AlreadyDone, Conflict }

/// <summary>
/// BR-101, "it was → it is": two phones of one farmer may change the same product. A field is only written when the server still has
/// what the phone saw before the change, so nobody overwrites a change they have not seen.
/// </summary>
internal static class ProductMerge
{
    private sealed record Field(string Name, bool IsPrice, Func<UpsertMyProductCommand, object?> Get, Action<UpsertMyProductCommand, object?> Set, Func<JsonElement, object?> Read);

    private static readonly Dictionary<string, Field> Fields = new[]
    {
        Of<string?>("name", p => p.Name, (p, v) => p.Name = v ?? string.Empty, v => v?.Trim()),
        Of("description", p => p.Description, (p, v) => p.Description = v, v => string.IsNullOrWhiteSpace(v) ? null : v.Trim()),
        Of("categoryId", p => p.CategoryId, (p, v) => p.CategoryId = v),
        Of("tagId", p => p.TagId, (p, v) => p.TagId = v),
        Of("unit", p => p.Unit, (p, v) => p.Unit = v, isPrice: true),
        Of("unitPrice", p => p.UnitPrice, (p, v) => p.UnitPrice = v, Money.Round, isPrice: true),
        Of("discountPercent", p => p.DiscountPercent, (p, v) => p.DiscountPercent = v, Money.Round, isPrice: true),
        Of("minOrderQuantity", p => p.MinOrderQuantity, (p, v) => p.MinOrderQuantity = v, v => Math.Round(v, 3)),
        Of("isAvailable", p => p.IsAvailable, (p, v) => p.IsAvailable = v),
        Of("isActive", p => p.IsAvailable, (p, v) => p.IsAvailable = v), // the same switch under the name the plan uses
        Of("requiresPreservation", p => p.RequiresPreservation, (p, v) => p.RequiresPreservation = v),
        Of("harvestedAt", p => p.HarvestedAt, (p, v) => p.HarvestedAt = v, v => v is { } time ? Moment(time) : null),
        Of("availableFrom", p => p.AvailableFrom, (p, v) => p.AvailableFrom = v),
        Of("expiresAt", p => p.ExpiresAt, (p, v) => p.ExpiresAt = v, Moment),
        Of("campaigns", p => p.Campaigns, (p, v) => p.Campaigns = v),
        Of("color", p => p.Color, (p, v) => p.Color = v)
    }.ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

    public static bool IsPrice(string field) => Fields.TryGetValue(field, out var known) && known.IsPrice;

    public static FieldDecision Decide(object? server, object? was, object? wanted) =>
        Equals(server, wanted) ? FieldDecision.AlreadyDone : Equals(server, was) ? FieldDecision.Set : FieldDecision.Conflict;

    /// <summary>The product as it is now, in the form the farmer's own save command takes.</summary>
    public static UpsertMyProductCommand Of(Product p) => new()
    {
        Id = p.Id, Name = p.Name, Description = p.Description, CategoryId = p.CategoryId, TagId = p.TagId, Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent,
        StockQuantity = p.StockQuantity, MinOrderQuantity = p.MinOrderQuantity, IsAvailable = p.IsAvailable, RequiresPreservation = p.RequiresPreservation, HarvestedAt = p.HarvestedAt,
        AvailableFrom = p.AvailableFrom, ExpiresAt = p.ExpiresAt, Campaigns = p.Campaigns, Color = p.Color
    };

    /// <summary>
    /// Writes every field without conflict into <paramref name="product"/>. Two changes of one field build on each other.
    /// <c>Values</c> is what the product has afterwards, for every field that was sent.
    /// </summary>
    public static (bool Changed, IReadOnlyList<SyncFieldConflictModel> Conflicts, IReadOnlyDictionary<string, JsonElement?> Values) Apply(UpsertMyProductCommand product, IReadOnlyList<SyncFieldChange> changes)
    {
        var changed = false;
        var conflicts = new List<SyncFieldConflictModel>();
        foreach (var change in changes)
        {
            if (change.Field is null || !Fields.TryGetValue(change.Field, out var field)) throw new BadRequestException(ErrorMessages.SyncUnreadable);
            var wanted = field.Read(change.Is);
            switch (Decide(field.Normal(product), field.Read(change.Was), wanted))
            {
                case FieldDecision.Set:
                    field.Set(product, wanted);
                    changed = true;
                    break;
                case FieldDecision.Conflict:
                    conflicts.Add(new SyncFieldConflictModel
                    {
                        Field = change.Field, Was = SyncJson.OrNull(change.Was), Is = SyncJson.OrNull(change.Is)
                    });
                    break;
            }
        }
        var values = changes.Select(c => c.Field).Distinct().ToDictionary(f => f, f => SyncJson.Write(Fields[f].Get(product)));
        foreach (var conflict in conflicts) conflict.Server = values[conflict.Field];
        return (changed, conflicts, values);
    }

    /// <summary>The server's value in the same form as a value from a phone (a browser cuts times to milliseconds).</summary>
    private static object? Normal(this Field field, UpsertMyProductCommand product) =>
        SyncJson.Write(field.Get(product)) is { } json ? field.Read(json) : null;

    public static DateTimeOffset Moment(DateTimeOffset time) => DateTimeOffset.FromUnixTimeMilliseconds(time.ToUnixTimeMilliseconds());

    private static Field Of<T>(string name, Func<UpsertMyProductCommand, T> get, Action<UpsertMyProductCommand, T> set, Func<T, T>? clean = null, bool isPrice = false) =>
        new(name, isPrice, p => get(p), (p, v) => set(p, (T)v!), json =>
        {
            if (SyncJson.OrNull(json) is null && default(T) is null) return clean is null ? default : clean(default!);
            try
            {
                var value = json.Deserialize<T>(SyncJson.Options)!;
                return clean is null ? value : clean(value);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                throw new BadRequestException(ErrorMessages.SyncUnreadable);
            }
        });
}

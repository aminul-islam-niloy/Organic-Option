using System.Text.Json;
using Npgsql;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.ApplicationLogic.SyncLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.UnitTests;

/// <summary>BR-101: "it was → it is", so that nobody overwrites a change they have not seen.</summary>
public class SyncRuleTests
{
    private static readonly Guid Vegetables = Guid.NewGuid();

    private static UpsertMyProductCommand Server() => new()
    {
        Name = "Onion", Description = null, CategoryId = Vegetables, Unit = ProductUnit.Kg, UnitPrice = 60, DiscountPercent = 5, MinOrderQuantity = 1, IsAvailable = true,
        ExpiresAt = new DateTimeOffset(2026, 12, 31, 10, 0, 0, 123, TimeSpan.Zero).AddTicks(4567)
    };

    private static JsonElement Json(object? value) => JsonSerializer.SerializeToElement(value);
    private static SyncFieldChange Change(string field, object? was, object? wanted) => new(field, Json(was), Json(wanted));

    [Theory]
    [InlineData(60, 60, 70, "Set")]
    [InlineData(70, 60, 70, "AlreadyDone")] // another phone wrote the same
    [InlineData(65, 60, 70, "Conflict")]
    [InlineData(70, 70, 70, "AlreadyDone")]
    public void The_servers_value_decides(int server, int was, int wanted, string decision) => Assert.Equal(decision, ProductMerge.Decide(server, was, wanted).ToString());

    [Fact]
    public void Fields_without_conflict_are_written_and_the_others_are_told()
    {
        var product = Server();
        var (changed, conflicts, values) = ProductMerge.Apply(product, new[] { Change("unitPrice", 55, 70), Change("name", "Onion", " Red onion "), Change("discountPercent", 0, 5) });
        Assert.True(changed);
        Assert.Equal(("Red onion", 60m, 5m), (product.Name, product.UnitPrice, product.DiscountPercent));
        var conflict = Assert.Single(conflicts);
        Assert.Equal(("unitPrice", 60m, 55m, 70m), (conflict.Field, conflict.Server!.Value.GetDecimal(), conflict.Was!.Value.GetDecimal(), conflict.Is!.Value.GetDecimal()));
        // What the server has now, for every field that was sent.
        Assert.Equal(new[] { "discountPercent", "name", "unitPrice" }, values.Keys.Order());
        Assert.Equal(("Red onion", 60m, 5m), (values["name"]!.Value.GetString(), values["unitPrice"]!.Value.GetDecimal(), values["discountPercent"]!.Value.GetDecimal()));
    }

    [Fact]
    public void A_date_from_the_phone_has_only_milliseconds()
    {
        var product = Server(); // …00.1234567 in the database
        var (changed, conflicts, _) = ProductMerge.Apply(product, new[] { Change("expiresAt", "2026-12-31T10:00:00.123Z", "2027-01-05T10:00:00.000Z") });
        Assert.True(changed && conflicts.Count == 0);
        (changed, conflicts, _) = ProductMerge.Apply(Server(), new[] { Change("expiresAt", "2026-12-30T10:00:00.000Z", "2026-12-31T10:00:00.123Z") });
        Assert.True(!changed && conflicts.Count == 0); // the server has it already
        (changed, conflicts, _) = ProductMerge.Apply(Server(), new[] { Change("expiresAt", "2026-12-31T10:00:00.122Z", "2027-01-05T10:00:00.000Z") });
        Assert.True(!changed && conflicts.Count == 1);
    }

    [Fact]
    public void A_conflict_tells_the_value_after_all_changes()
    {
        var (_, conflicts, values) = ProductMerge.Apply(Server(), new[] { Change("unitPrice", 55, 70), Change("unitPrice", 60, 65) });
        Assert.Equal(65, Assert.Single(conflicts).Server!.Value.GetDecimal());
        Assert.Equal(65, values["unitPrice"]!.Value.GetDecimal());
    }

    [Fact]
    public void Values_are_compared_by_meaning_not_by_spelling()
    {
        var product = Server();
        var (_, conflicts, _) = ProductMerge.Apply(product, new[]
        {
            Change("unitPrice", 60.000m, 61.5m), Change("description", "", "Fresh"), Change("isActive", true, false), Change("unit", "kg", "gram"),
            Change("expiresAt", "2026-12-31T16:00:00.123+06:00", "2027-01-02T16:00:00+06:00"), Change("availableFrom", null, "2026-12-30")
        });
        Assert.Empty(conflicts);
        Assert.Equal((61.5m, "Fresh", false, ProductUnit.Gram), (product.UnitPrice, product.Description, product.IsAvailable, product.Unit));
        Assert.Equal(new DateTimeOffset(2027, 1, 2, 10, 0, 0, TimeSpan.Zero), product.ExpiresAt);
        Assert.Equal(new DateOnly(2026, 12, 30), product.AvailableFrom);
    }

    [Fact]
    public void Two_changes_of_one_field_build_on_each_other()
    {
        var product = Server();
        var (_, conflicts, _) = ProductMerge.Apply(product, new[] { Change("unitPrice", 60, 65), Change("unitPrice", 65, 70) });
        Assert.Empty(conflicts);
        Assert.Equal(70, product.UnitPrice);
    }

    [Fact]
    public void An_unknown_field_or_a_wrong_type_is_refused()
    {
        Assert.Equal(ErrorMessages.SyncUnreadable, Assert.Throws<BadRequestException>(() => ProductMerge.Apply(Server(), new[] { Change("status", "active", "blocked") })).Message);
        Assert.Equal(ErrorMessages.SyncUnreadable, Assert.Throws<BadRequestException>(() => ProductMerge.Apply(Server(), new[] { Change("unitPrice", 60, "cheap") })).Message);
        Assert.Equal(ErrorMessages.SyncUnreadable, Assert.Throws<BadRequestException>(() => ProductMerge.Apply(Server(), new[] { Change("unitPrice", 60, null) })).Message);
    }

    [Fact]
    public void Only_a_problem_of_the_server_is_tried_again()
    {
        Assert.True(SyncErrors.IsTemporary(new ConflictException(ErrorMessages.TooBusy)));
        Assert.True(SyncErrors.IsTemporary(new InvalidOperationException("x", new NpgsqlException("no connection"))));
        Assert.True(SyncErrors.IsTemporary(new TimeoutException()));
        Assert.False(SyncErrors.IsTemporary(new ConflictException(ErrorMessages.OfferNotAvailable)));
        Assert.False(SyncErrors.IsTemporary(new BadRequestException(ErrorMessages.DeliveryClosed)));
        Assert.False(SyncErrors.IsTemporary(new InvalidOperationException()));
    }

    [Fact]
    public void A_refusal_is_a_sentence_and_never_json()
    {
        Assert.Equal("Too cheap.", SyncErrors.TextOf(new ValidationException("UnitPrice", "Too cheap.")));
        Assert.Equal(ErrorMessages.ProductNotFound, SyncErrors.TextOf(new NotFoundException(ErrorMessages.ProductNotFound)));
        Assert.Null(SyncErrors.TextOf(new NullReferenceException()));
    }
}

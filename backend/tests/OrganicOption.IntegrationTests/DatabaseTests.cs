using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>What the real database adds to the entities: migrations, seed data, constraints, filters, encryption.</summary>
[Collection(ApiCollection.Name)]
public class DatabaseTests
{
    private readonly ApiFixture _fixture;
    public DatabaseTests(ApiFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task The_migrations_build_an_empty_database_and_match_the_entities()
    {
        var (applied, known, changed) = await _fixture.DbAsync(async db =>
            ((await db.Database.GetAppliedMigrationsAsync()).ToList(), db.Database.GetMigrations().ToList(), db.Database.HasPendingModelChanges()));
        Assert.NotEmpty(known);
        Assert.Equal(known, applied);
        Assert.False(changed, "An entity or its configuration changed without a migration.");
    }

    [DockerFact]
    public async Task The_seed_data_is_there()
    {
        var keys = await _fixture.DbAsync(db => db.PlatformSettings.Select(s => s.Key).ToListAsync());
        var expected = typeof(PlatformSettingKeys).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!);
        Assert.Empty(expected.Except(keys));
        Assert.True(await _fixture.DbAsync(db => db.Wallets.AnyAsync(w => w.OwnerType == WalletOwnerType.Platform)));
        Assert.True(await _fixture.DbAsync(db => db.DeliveryChargeRules.AnyAsync()));

        var categories = (await _fixture.Api.GetAsync("PublicCatalog/Categories")).Ok();
        Assert.Contains(categories.EnumerateArray(), c => c.GetProperty("slug").GetString() == "vegetables");
    }

    [DockerFact]
    public async Task The_database_refuses_an_unknown_status()
    {
        var farm = await _fixture.FarmAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => _fixture.DbAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE shop.\"Shops\" SET \"Status\" = 'sleeping' WHERE \"Id\" = {farm.Id}")));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [DockerFact]
    public async Task A_deleted_row_stays_hidden_and_its_unique_value_is_free_again()
    {
        var slug = $"tag-{Guid.NewGuid():N}";
        var first = new ProductTag { Id = Guid.NewGuid(), Name = "First", Slug = slug };
        await _fixture.SaveAsync(first);
        await Assert.ThrowsAsync<DbUpdateException>(() => _fixture.SaveAsync(new ProductTag { Id = Guid.NewGuid(), Name = "Too early", Slug = slug }));

        await _fixture.DbAsync(async db =>
        {
            db.ProductTags.Remove(await db.ProductTags.SingleAsync(t => t.Id == first.Id));
            return await db.SaveChangesAsync();
        });

        Assert.False(await _fixture.DbAsync(db => db.ProductTags.AnyAsync(t => t.Id == first.Id)));
        var row = await _fixture.DbAsync(db => db.ProductTags.IgnoreQueryFilters().SingleAsync(t => t.Id == first.Id));
        Assert.True(row.IsDeleted);
        Assert.NotNull(row.DeletedDateTime);
        await _fixture.SaveAsync(new ProductTag { Id = Guid.NewGuid(), Name = "Second", Slug = slug });
    }

    [DockerFact]
    public async Task A_deleted_product_is_gone_for_customers()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 5);
        Assert.Equal(200, (await _fixture.Api.GetAsync($"PublicCatalog/GetProduct/{product}")).Status);

        await _fixture.DbAsync(async db =>
        {
            db.Products.Remove(await db.Products.SingleAsync(p => p.Id == product));
            return await db.SaveChangesAsync();
        });

        Assert.Equal(404, (await _fixture.Api.GetAsync($"PublicCatalog/GetProduct/{product}")).Status);
        var customer = await _fixture.CustomerAsync();
        Assert.Equal(404, (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 1 }, customer.Token)).Status);
    }

    [DockerFact]
    public async Task Personal_numbers_are_unreadable_in_the_table()
    {
        var farm = await _fixture.FarmAsync();
        var stored = await _fixture.DbAsync(db => db.Database
            .SqlQuery<string>($"SELECT \"NationalId\" AS \"Value\" FROM shop.\"FarmerProfiles\" WHERE \"UserId\" = {farm.Owner.Id}").SingleAsync());
        Assert.DoesNotContain("1234567890123", stored);
        Assert.Equal("1234567890123", await _fixture.DbAsync(db => db.FarmerProfiles.Where(f => f.UserId == farm.Owner.Id).Select(f => f.NationalId).SingleAsync()));
    }
}

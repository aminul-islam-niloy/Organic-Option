using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Infrastructure.Persistence;
using OrganicOption.Shared.Security;
using Testcontainers.PostgreSql;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>A person with an access token.</summary>
public sealed record Person(Guid Id, string Token);

public sealed record Farm(Guid Id, Person Owner);

/// <summary>
/// One PostgreSQL + PostGIS container and one API for the whole run. The API makes the database itself at start, with the
/// real migrations and their seed data. Tests share the database: each one adds its own people, shops and goods and looks
/// only at those, so the order of the tests does not matter.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    /// <summary>The same versions as the development database.</summary>
    public const string DatabaseImage = "postgis/postgis:18-3.6-alpine";

    private PostgreSqlContainer? _database;
    private ApiFactory? _api;

    public ApiFactory Api => _api ?? throw new InvalidOperationException("Not started; tests need [DockerFact] or [DockerTheory].");
    public string ConnectionString => _database!.GetConnectionString();

    public async Task InitializeAsync()
    {
        if (DockerProbe.Missing is not null) return;
        _database = new PostgreSqlBuilder(DatabaseImage)
            // Nothing has to survive a crash here, so no waiting for the disk.
            .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "shared_buffers=32MB")
            .WithCreateParameterModifier(p => p.HostConfig!.Memory = 512L * 1024 * 1024)
            .Build();
        await _database.StartAsync();
        _api = new ApiFactory(ConnectionString, ("Database:MigrateOnStartup", "true"));
        _ = _api.Server; // starts it: migrations and seed data
        await SaveAsync(new UserProfile
        {
            Id = AdminId, UserName = "admin@example.test", Email = "admin@example.test", FirstName = "First", LastName = "Admin", Roles = UserRoles.Admin | UserRoles.SuperAdmin
        });
    }

    public async Task DisposeAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
        if (_database is not null) await _database.DisposeAsync();
    }

    /// <summary>Works on the database directly, with the same context (filters, audit, encryption) as the API.</summary>
    public async Task<T> DbAsync<T>(Func<CoreDbContext, Task<T>> work)
    {
        await using var scope = Api.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CoreDbContext>());
    }

    public Task SaveAsync(params object[] entities) => DbAsync(db =>
    {
        db.AddRange(entities);
        return db.SaveChangesAsync();
    });

    // ---------------------------------------------------------------- people, shops and goods

    /// <summary>The first super admin, with a profile like everybody who has signed in.</summary>
    public static Guid AdminId { get; } = Guid.NewGuid();
    public static string AdminToken { get; } = TestTokens.Create(AdminId, new[] { AppRoles.Admin, AppRoles.SuperAdmin });

    public Task<Person> CustomerAsync() => PersonAsync(UserRoles.Customer, AppRoles.Customer);

    public async Task<Person> PersonAsync(UserRoles role, string realmRole)
    {
        var id = Guid.NewGuid();
        var email = $"{id:N}@example.test";
        await SaveAsync(new UserProfile { Id = id, UserName = email, Email = email, FirstName = "Test", LastName = realmRole, PhoneNumber = "01700000000", Roles = role });
        return new Person(id, TestTokens.Create(id, new[] { realmRole }, email));
    }

    /// <summary>An open shop at this place whose commission is <paramref name="commissionPercent"/>.</summary>
    public async Task<Farm> FarmAsync(double latitude = 23.7465, double longitude = 90.3760, decimal commissionPercent = 10, ShopStatus status = ShopStatus.Active)
    {
        var owner = await PersonAsync(UserRoles.Farmer, AppRoles.Farmer);
        var id = Guid.NewGuid();
        await SaveAsync(
            new FarmerProfile { Id = Guid.NewGuid(), UserId = owner.Id, NationalId = "1234567890123", VerificationStatus = VerificationStatus.Approved },
            new Shop
            {
                Id = id, OwnerUserId = owner.Id, Name = $"Farm {id:N}", Slug = $"farm-{id:N}", ContactPhone = "01700000001", Status = status,
                Address = Dhaka, Location = GeoPoints.Create(latitude, longitude)
            },
            new CommissionTerm { Id = Guid.NewGuid(), ShopId = id, Percent = commissionPercent, ValidFrom = DateTimeOffset.UtcNow.AddDays(-1) },
            await SignatureAsync(AgreementParty.Farmer, owner, commissionPercent, shopId: id));
        return new Farm(id, owner);
    }

    public async Task<Guid> ProductAsync(Farm farm, decimal price, decimal stock, decimal discountPercent = 0)
    {
        var id = Guid.NewGuid();
        var category = await DbAsync(db => db.ProductCategories.Where(c => c.Slug == "vegetables").Select(c => c.Id).FirstAsync());
        await SaveAsync(new Product
        {
            Id = id, ShopId = farm.Id, CategoryId = category, Name = $"Goods {id:N}", Unit = ProductUnit.Kg, UnitPrice = price, DiscountPercent = discountPercent,
            StockQuantity = stock, MinOrderQuantity = 1, ExpiresAt = DateTimeOffset.UtcNow.AddDays(3)
        });
        return id;
    }

    /// <summary>A rider on shift at this place who gets <paramref name="sharePercent"/> of the delivery charge.</summary>
    public async Task<Person> RiderAsync(double latitude, double longitude, decimal sharePercent)
    {
        var person = await PersonAsync(UserRoles.Rider, AppRoles.Rider);
        var id = Guid.NewGuid();
        await SaveAsync(
            new RiderProfile
            {
                Id = id, UserId = person.Id, PhoneNumber = "01800000002", Address = Dhaka, VerificationStatus = VerificationStatus.Approved, IsOnShift = true,
                BagType = BagType.Large, CurrentLocation = GeoPoints.Create(latitude, longitude), LastLocationAt = DateTimeOffset.UtcNow
            },
            new RiderShift { Id = Guid.NewGuid(), RiderId = id, StartedAt = DateTimeOffset.UtcNow, BagType = BagType.Large, VehicleType = VehicleType.Bicycle },
            new CommissionTerm { Id = Guid.NewGuid(), RiderId = id, Percent = sharePercent, ValidFrom = DateTimeOffset.UtcNow.AddDays(-1) },
            await SignatureAsync(AgreementParty.Rider, person, sharePercent, riderId: id));
        return person;
    }

    /// <summary>The signature under the agreement in force; without it nobody may sell or deliver (BR-86).</summary>
    private async Task<SignedAgreement> SignatureAsync(AgreementParty party, Person signer, decimal percent, Guid? shopId = null, Guid? riderId = null)
    {
        var text = await DbAsync(db => db.AgreementTexts.AsNoTracking().Where(t => t.Party == party && t.PublishedAt != null).OrderByDescending(t => t.Version).FirstAsync());
        return new SignedAgreement
        {
            Id = Guid.NewGuid(), ShopId = shopId, RiderId = riderId, TextId = text.Id, Version = text.Version, Percent = percent, PercentFrom = DateTimeOffset.UtcNow.AddDays(-1),
            Title = text.TitleEn, Body = text.BodyEn, BusinessName = "Test", SignerName = "Test", SignedBy = signer.Id, SignedAt = DateTimeOffset.UtcNow, SignatureUrl = "test"
        };
    }

    /// <summary>Goods in the cart that are not kept for the customer, as after the hold time is over: others may take them.</summary>
    public Task PutInCartAsync(Person customer, Guid productId, decimal quantity) =>
        SaveAsync(new CartItem { Id = Guid.NewGuid(), CustomerId = customer.Id, ProductId = productId, Quantity = quantity });

    /// <summary>The delivery place of all orders, about 2.5 km from the usual shop.</summary>
    public static object Target { get; } = new
    {
        latitude = 23.7330, longitude = 90.3960, recipientName = "Test Customer", recipientPhone = "01711000000",
        address = new { district = "Dhaka", area = "Ramna", addressLine = "Road 1" }
    };

    public Task<Answer> PlaceOrderAsync(Person customer, string? couponCode = null, Guid? requestId = null) =>
        Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = "cash_on_delivery", couponCode, clientRequestId = requestId }, customer.Token);

    public Task<Product> LoadProductAsync(Guid id) => DbAsync(db => db.Products.AsNoTracking().FirstAsync(p => p.Id == id));

    private static PostalAddress Dhaka => new() { District = "Dhaka", Area = "Test area", AddressLine = "Road 1" };
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

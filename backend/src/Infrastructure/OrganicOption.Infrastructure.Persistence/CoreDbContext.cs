using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Shared.Contracts;

namespace OrganicOption.Infrastructure.Persistence;

public class CoreDbContext : DbContext, ICoreDbContext
{
    private readonly ICurrentUserService? _currentUserService;
    private readonly Security.FieldProtector? _fieldProtector;
    private readonly Conventions.FileAddresses? _files;

    /// <param name="fieldProtector">Encrypts [Encrypted] columns; null only at design time (migrations), never at runtime.</param>
    /// <param name="files">Puts the server name before [FileAddress] columns; null only at design time.</param>
    public CoreDbContext(DbContextOptions<CoreDbContext> options, ICurrentUserService? currentUserService = null,
        Security.FieldProtector? fieldProtector = null, Conventions.FileAddresses? files = null)
        : base(options)
    {
        _files = files;
        _currentUserService = currentUserService;
        _fieldProtector = fieldProtector;
    }

    // identity
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserAddress> UserAddresses => Set<UserAddress>();
    public DbSet<UserDevice> UserDevices => Set<UserDevice>();
    public DbSet<UserLoginLog> UserLoginLogs => Set<UserLoginLog>();
    public DbSet<UserActionToken> UserActionTokens => Set<UserActionToken>();
    public DbSet<PhoneCode> PhoneCodes => Set<PhoneCode>();
    public DbSet<ProfileChange> ProfileChanges => Set<ProfileChange>();
    public DbSet<SyncOperation> SyncOperations => Set<SyncOperation>();

    // shop
    public DbSet<FarmerProfile> FarmerProfiles => Set<FarmerProfile>();
    public DbSet<Shop> Shops => Set<Shop>();
    public DbSet<ShopReview> ShopReviews => Set<ShopReview>();
    public DbSet<ShopVipCustomer> ShopVipCustomers => Set<ShopVipCustomer>();
    public DbSet<FavoriteShop> FavoriteShops => Set<FavoriteShop>();
    public DbSet<FavoriteProduct> FavoriteProducts => Set<FavoriteProduct>();
    public DbSet<OrderCancelRequest> OrderCancelRequests => Set<OrderCancelRequest>();
    public DbSet<OrderComplaint> OrderComplaints => Set<OrderComplaint>();
    public DbSet<OrderComplaintItem> OrderComplaintItems => Set<OrderComplaintItem>();
    public DbSet<OrderComplaintPhoto> OrderComplaintPhotos => Set<OrderComplaintPhoto>();

    // catalog
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<ProductPriceHistory> ProductPriceHistories => Set<ProductPriceHistory>();

    // sales
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<SaleCampaign> SaleCampaigns => Set<SaleCampaign>();
    public DbSet<ProductSale> ProductSales => Set<ProductSale>();
    public DbSet<DeliverySlot> DeliverySlots => Set<DeliverySlot>();
    public DbSet<Hub> Hubs => Set<Hub>();
    public DbSet<OrderRequest> OrderRequests => Set<OrderRequest>();
    public DbSet<OrderRequestItem> OrderRequestItems => Set<OrderRequestItem>();
    public DbSet<OrderRequestQuote> OrderRequestQuotes => Set<OrderRequestQuote>();
    public DbSet<OrderRequestQuoteItem> OrderRequestQuoteItems => Set<OrderRequestQuoteItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();
    public DbSet<CustomerReward> CustomerRewards => Set<CustomerReward>();
    public DbSet<ShopOrder> ShopOrders => Set<ShopOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentOrder> PaymentOrders => Set<PaymentOrder>();

    // delivery
    public DbSet<RiderProfile> RiderProfiles => Set<RiderProfile>();
    public DbSet<RiderShift> RiderShifts => Set<RiderShift>();
    public DbSet<DeliveryOffer> DeliveryOffers => Set<DeliveryOffer>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<PastDelivery> PastDeliveries => Set<PastDelivery>();
    public DbSet<DeliveryProof> DeliveryProofs => Set<DeliveryProof>();
    public DbSet<GoodsReturn> GoodsReturns => Set<GoodsReturn>();

    // finance
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<WithdrawalRequest> WithdrawalRequests => Set<WithdrawalRequest>();
    public DbSet<CashDeposit> CashDeposits => Set<CashDeposit>();
    public DbSet<WalletCorrection> WalletCorrections => Set<WalletCorrection>();
    public DbSet<AdminLog> AdminLogs => Set<AdminLog>();
    public DbSet<MoneyCheck> MoneyChecks => Set<MoneyCheck>();
    public DbSet<GoodsCompensation> GoodsCompensations => Set<GoodsCompensation>();
    public DbSet<CommissionTerm> CommissionTerms => Set<CommissionTerm>();
    public DbSet<SignedAgreement> SignedAgreements => Set<SignedAgreement>();

    // content
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<BlogComment> BlogComments => Set<BlogComment>();
    public DbSet<ContentPage> ContentPages => Set<ContentPage>();
    public DbSet<AgreementText> AgreementTexts => Set<AgreementText>();
    public DbSet<FaqItem> FaqItems => Set<FaqItem>();
    public DbSet<AgriInputPrice> AgriInputPrices => Set<AgriInputPrice>();
    public DbSet<MarketPrice> MarketPrices => Set<MarketPrice>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<SmsMessage> SmsMessages => Set<SmsMessage>();

    // config
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();
    public DbSet<DeliveryChargeRule> DeliveryChargeRules => Set<DeliveryChargeRule>();

    public async Task<long> NextOrderNumberAsync(CancellationToken cancellationToken) =>
        await Database.SqlQueryRaw<long>("SELECT nextval('sales.\"OrderNoSeq\"') AS \"Value\"")
            .SingleAsync(cancellationToken);

    public async Task<long> NextSupportTicketNumberAsync(CancellationToken cancellationToken) =>
        await Database.SqlQueryRaw<long>("SELECT nextval('content.\"SupportTicketNoSeq\"') AS \"Value\"")
            .SingleAsync(cancellationToken);

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditInformation();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ApplyAuditInformation();
        return base.SaveChanges();
    }

    private void ApplyAuditInformation()
    {
        var now = DateTimeOffset.UtcNow;
        var userId = _currentUserService?.UserId ?? "SYSTEM";

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedBy ??= userId;
                    entry.Entity.CreatedDateTime = now;
                    entry.Entity.LastModifiedBy = userId;
                    entry.Entity.LastModifiedDateTime = now;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(IAuditableEntity.CreatedBy)).IsModified = false;
                    entry.Property(nameof(IAuditableEntity.CreatedDateTime)).IsModified = false;
                    entry.Entity.LastModifiedBy = userId;
                    entry.Entity.LastModifiedDateTime = now;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ISoftDelete>())
        {
            if (entry.State == EntityState.Deleted)
            {
                // Deletes of soft-deletable rows become updates (reference behaviour: IsDeleted + DeletedDateTime).
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedDateTime = now;
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    /// <summary>[Encrypted] string properties: ciphertext column length + AES-GCM value converter (see FieldProtector).</summary>
    private void ApplyEncryptedColumns(ModelBuilder modelBuilder)
    {
        var converter = _fieldProtector is null ? null
            : new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<string, string>(
                v => _fieldProtector.Protect(v)!, v => _fieldProtector.Unprotect(v)!);
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties())
                     .Where(p => p.ClrType == typeof(string) && p.PropertyInfo?.IsDefined(typeof(Domain.Common.EncryptedAttribute), false) == true))
        {
            property.SetMaxLength(Domain.Common.EncryptedAttribute.ColumnLength);
            if (converter is not null) property.SetValueConverter(converter);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasSequence<long>("OrderNoSeq", "sales").StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<long>("SupportTicketNoSeq", "content").StartsAt(1).IncrementsBy(1);

        // geography lat/lon helpers (see GeoSql and migration GeoHelperFunctions).
        modelBuilder.HasDbFunction(typeof(Common.Geo.GeoSql).GetMethod(nameof(Common.Geo.GeoSql.Latitude))!).HasName("geo_lat").HasSchema("public");
        modelBuilder.HasDbFunction(typeof(Common.Geo.GeoSql).GetMethod(nameof(Common.Geo.GeoSql.Longitude))!).HasName("geo_lon").HasSchema("public");

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CoreDbContext).Assembly);
        Conventions.EnumConventions.Apply(modelBuilder);
        ApplyEncryptedColumns(modelBuilder);
        if (_files is { } files)
            foreach (var property in Conventions.FileAddresses.Of(modelBuilder))
                property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<string, string>(v => files.Shorten(v), v => files.Full(v)));

        // Global soft-delete filter for every ISoftDelete entity (reference: HasQueryFilter(e => !e.IsDeleted)).
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ISoftDelete).IsAssignableFrom(t.ClrType) && t.BaseType is null))
        {
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var body = Expression.Not(Expression.Property(parameter, nameof(ISoftDelete.IsDeleted)));
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Common.Contracts;

/// <summary>EF Core context as seen by the Application layer (reference: ICoreDbContext).</summary>
public interface ICoreDbContext
{
    // identity
    DbSet<UserProfile> UserProfiles { get; }
    DbSet<UserAddress> UserAddresses { get; }
    DbSet<UserDevice> UserDevices { get; }
    DbSet<UserLoginLog> UserLoginLogs { get; }
    DbSet<UserActionToken> UserActionTokens { get; }

    // shop
    DbSet<FarmerProfile> FarmerProfiles { get; }
    DbSet<Shop> Shops { get; }
    DbSet<ShopReview> ShopReviews { get; }
    DbSet<FavoriteShop> FavoriteShops { get; }
    DbSet<FavoriteProduct> FavoriteProducts { get; }
    DbSet<OrderCancelRequest> OrderCancelRequests { get; }
    DbSet<OrderComplaint> OrderComplaints { get; }
    DbSet<OrderComplaintItem> OrderComplaintItems { get; }
    DbSet<OrderComplaintPhoto> OrderComplaintPhotos { get; }

    // catalog
    DbSet<ProductCategory> ProductCategories { get; }
    DbSet<ProductTag> ProductTags { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<ProductPriceHistory> ProductPriceHistories { get; }

    // sales
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<ShopOrder> ShopOrders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistories { get; }
    DbSet<Payment> Payments { get; }

    // delivery
    DbSet<RiderProfile> RiderProfiles { get; }
    DbSet<RiderShift> RiderShifts { get; }
    DbSet<DeliveryOffer> DeliveryOffers { get; }
    DbSet<Delivery> Deliveries { get; }

    // finance
    DbSet<Wallet> Wallets { get; }
    DbSet<WalletTransaction> WalletTransactions { get; }
    DbSet<WithdrawalRequest> WithdrawalRequests { get; }
    DbSet<CashDeposit> CashDeposits { get; }

    // content
    DbSet<BlogPost> BlogPosts { get; }
    DbSet<MarketPrice> MarketPrices { get; }
    DbSet<Feedback> Feedbacks { get; }
    DbSet<Notification> Notifications { get; }

    // config
    DbSet<PlatformSetting> PlatformSettings { get; }
    DbSet<DeliveryChargeRule> DeliveryChargeRules { get; }

    DatabaseFacade Database { get; }

    DbSet<TEntity> Set<TEntity>() where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Next value of the order-number sequence <c>sales."OrderNoSeq"</c>.</summary>
    Task<long> NextOrderNumberAsync(CancellationToken cancellationToken);
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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
    DbSet<PhoneCode> PhoneCodes { get; }
    DbSet<ProfileChange> ProfileChanges { get; }
    DbSet<SyncOperation> SyncOperations { get; }

    // shop
    DbSet<FarmerProfile> FarmerProfiles { get; }
    DbSet<Shop> Shops { get; }
    DbSet<ShopReview> ShopReviews { get; }
    DbSet<ShopVipCustomer> ShopVipCustomers { get; }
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
    DbSet<Certificate> Certificates { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<ProductPriceHistory> ProductPriceHistories { get; }

    // sales
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<SaleCampaign> SaleCampaigns { get; }
    DbSet<ProductSale> ProductSales { get; }
    DbSet<DeliverySlot> DeliverySlots { get; }
    DbSet<Hub> Hubs { get; }
    DbSet<OrderRequest> OrderRequests { get; }
    DbSet<OrderRequestItem> OrderRequestItems { get; }
    DbSet<OrderRequestQuote> OrderRequestQuotes { get; }
    DbSet<OrderRequestQuoteItem> OrderRequestQuoteItems { get; }
    DbSet<Coupon> Coupons { get; }
    DbSet<CouponRedemption> CouponRedemptions { get; }
    DbSet<CustomerReward> CustomerRewards { get; }
    DbSet<ShopOrder> ShopOrders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistories { get; }
    DbSet<Payment> Payments { get; }
    DbSet<PaymentOrder> PaymentOrders { get; }

    // delivery
    DbSet<RiderProfile> RiderProfiles { get; }
    DbSet<RiderShift> RiderShifts { get; }
    DbSet<DeliveryOffer> DeliveryOffers { get; }
    DbSet<Delivery> Deliveries { get; }
    DbSet<PastDelivery> PastDeliveries { get; }
    DbSet<DeliveryProof> DeliveryProofs { get; }
    DbSet<GoodsReturn> GoodsReturns { get; }

    // finance
    DbSet<Wallet> Wallets { get; }
    DbSet<WalletTransaction> WalletTransactions { get; }
    DbSet<WithdrawalRequest> WithdrawalRequests { get; }
    DbSet<CashDeposit> CashDeposits { get; }
    DbSet<WalletCorrection> WalletCorrections { get; }
    DbSet<AdminLog> AdminLogs { get; }
    DbSet<MoneyCheck> MoneyChecks { get; }
    DbSet<GoodsCompensation> GoodsCompensations { get; }
    DbSet<CommissionTerm> CommissionTerms { get; }
    DbSet<SignedAgreement> SignedAgreements { get; }

    // content
    DbSet<BlogPost> BlogPosts { get; }
    DbSet<BlogComment> BlogComments { get; }
    DbSet<ContentPage> ContentPages { get; }
    DbSet<AgreementText> AgreementTexts { get; }
    DbSet<FaqItem> FaqItems { get; }
    DbSet<SupportTicket> SupportTickets { get; }
    DbSet<SupportMessage> SupportMessages { get; }
    DbSet<AgriInputPrice> AgriInputPrices { get; }
    DbSet<MarketPrice> MarketPrices { get; }
    DbSet<Feedback> Feedbacks { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<SmsMessage> SmsMessages { get; }

    // config
    DbSet<PlatformSetting> PlatformSettings { get; }
    DbSet<DeliveryChargeRule> DeliveryChargeRules { get; }

    DatabaseFacade Database { get; }
    ChangeTracker ChangeTracker { get; }

    DbSet<TEntity> Set<TEntity>() where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Next value of the order-number sequence <c>sales."OrderNoSeq"</c>.</summary>
    Task<long> NextOrderNumberAsync(CancellationToken cancellationToken);
    Task<long> NextSupportTicketNumberAsync(CancellationToken cancellationToken);
}

using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.ShopLogic;

/// <summary>
/// Which shops customers and guests may see: active ones, and of the hub shops only those the admin shows (BR-107). Every public
/// list, page, search and coupon asks here, so a hidden shop is hidden everywhere. The rule for the cart and the checkout is
/// <see cref="Shop.IsOrderable"/>.
/// </summary>
public static class PublicShops
{
    /// <param name="orOwnedBy">This person also sees their own shop in every state.</param>
    public static IQueryable<Shop> Public(this IQueryable<Shop> shops, Guid? orOwnedBy = null) => orOwnedBy is { } owner
        ? shops.Where(s => (s.Status == ShopStatus.Active && s.ShownToCustomers) || s.OwnerUserId == owner)
        : shops.Where(s => s.Status == ShopStatus.Active && s.ShownToCustomers);

    public static IQueryable<Product> OfPublicShops(this IQueryable<Product> products) =>
        products.Where(p => p.Shop!.Status == ShopStatus.Active && p.Shop.ShownToCustomers);

    /// <summary>Platform coupons, and those of public shops.</summary>
    public static IQueryable<Coupon> OfPublicShops(this IQueryable<Coupon> coupons) =>
        coupons.Where(c => c.ShopId == null || (c.Shop!.Status == ShopStatus.Active && c.Shop.ShownToCustomers));

    public static IQueryable<FavoriteShop> OfPublicShops(this IQueryable<FavoriteShop> favorites) =>
        favorites.Where(f => f.Shop!.Status == ShopStatus.Active && f.Shop.ShownToCustomers);

    public static IQueryable<FavoriteProduct> OfPublicShops(this IQueryable<FavoriteProduct> favorites) =>
        favorites.Where(f => f.Product!.Shop!.Status == ShopStatus.Active && f.Product.Shop.ShownToCustomers);
}

using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.CartLogic;

internal sealed record CartProblem(CartProblemType Type, string Text)
{
    /// <summary>The goods are the problem, not the product or the shop: a smaller quantity or a later try can help.</summary>
    public bool IsShortage => Type is CartProblemType.SoldOut or CartProblemType.NotEnough or CartProblemType.HeldByOthers;
}

internal static class CartRules
{
    /// <summary>Why a cart line cannot be ordered (BR-11, BR-82) in the customer's language, or null.</summary>
    /// <param name="heldByOthers">Quantity kept for other customers at this moment.</param>
    /// <param name="shopShown">False = customers cannot see the shop (BR-107): its goods are like goods that are not on sale.</param>
    public static CartProblem? Check(Product p, decimal quantity, decimal heldByOthers, DateTimeOffset now, bool shopOrderable, bool bangla, bool shopShown = true)
    {
        CartProblem Problem(CartProblemType type, string en, string bn) => new(type, bangla ? bn : en);
        string N(decimal value) => BangladeshTime.Digits(value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), bangla);

        if (p.IsDeleted || p.Status is not (ProductStatus.Active or ProductStatus.Expired) || !p.IsAvailable || !shopShown)
            return Problem(CartProblemType.Unavailable, "No longer available", "আর পাওয়া যাচ্ছে না");
        if (p.Status == ProductStatus.Expired || p.ExpiresAt <= now) return Problem(CartProblemType.Expired, "Expired", "মেয়াদোত্তীর্ণ");
        if (!shopOrderable) return Problem(CartProblemType.ShopClosed, "Shop is closed", "দোকান বন্ধ");
        if (p.StockQuantity <= 0) return Problem(CartProblemType.SoldOut, "Sold out", "স্টক শেষ");
        if (quantity < p.MinOrderQuantity)
            return Problem(CartProblemType.BelowMinimum, $"Minimum order is {N(p.MinOrderQuantity)}", $"সর্বনিম্ন অর্ডার {N(p.MinOrderQuantity)}");

        var available = Available(p, heldByOthers);
        if (quantity <= available) return null;
        if (available < p.MinOrderQuantity && heldByOthers > 0)
            return Problem(CartProblemType.HeldByOthers, "The last ones are in other customers' carts. Try again in a few minutes.",
                "শেষ পণ্যগুলো এখন অন্য ক্রেতাদের কার্টে। কয়েক মিনিট পরে আবার চেষ্টা করুন।");
        return heldByOthers > 0 && quantity <= p.StockQuantity
            ? Problem(CartProblemType.NotEnough, $"Only {N(available)} free right now", $"এখন মাত্র {N(available)} পাওয়া যাচ্ছে")
            : Problem(CartProblemType.NotEnough, $"Only {N(available)} left", $"আর মাত্র {N(available)} আছে");
    }

    /// <summary>What this customer can take: the stock without the goods kept for others.</summary>
    public static decimal Available(Product p, decimal heldByOthers) => Math.Max(0, p.StockQuantity - heldByOthers);
}

internal static class CartHolds
{
    public static bool IsActive(CartItem line, DateTimeOffset now) => line.HeldUntil > now;

    /// <summary>
    /// Starts a hold, or makes a running one last at least <paramref name="minutes"/> more. One hold never runs longer
    /// than <paramref name="maxMinutes"/> in all, so nobody can keep goods away from others by reloading a page.
    /// </summary>
    public static void Keep(CartItem line, DateTimeOffset now, int minutes, int maxMinutes)
    {
        if (!IsActive(line, now))
        {
            if (minutes <= 0) Release(line);
            else (line.HeldSince, line.HeldUntil) = (now, now.AddMinutes(minutes));
            return;
        }
        var until = now.AddMinutes(minutes);
        var last = line.HeldSince!.Value.AddMinutes(maxMinutes);
        if (until > last) until = last;
        if (until > line.HeldUntil) line.HeldUntil = until;
    }

    public static void Release(CartItem line) => (line.HeldSince, line.HeldUntil) = (null, null);
}

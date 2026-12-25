using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.Common;

public static partial class Slug
{
    /// <summary>URL slug from a name; non-latin names (Bangla) fall back to a short random suffix.</summary>
    public static string From(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        var slug = NonAlphaNumeric().Replace(sb.ToString().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > 60) slug = slug[..60].Trim('-');
        return slug.Length == 0 ? RandomSuffix() : slug;
    }

    public static string RandomSuffix() => Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumeric();
}

public static class Money
{
    /// <summary>Taka rounding half-up to 2 decimals.</summary>
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

public static class CoreServiceExtensions
{
    /// <summary>Loads the caller's active profile or throws.</summary>
    public static async Task<UserProfile> GetActiveProfileAsync(this ICoreService service, CancellationToken cancellationToken)
    {
        var profile = await service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == service.CurrentUserId, cancellationToken)
                      ?? throw new NotFoundException(ErrorMessages.ProfileNotFound);
        if (profile.Status != UserStatus.Active)
            throw new ForbiddenException(ErrorMessages.AccountSuspended);
        return profile;
    }

    /// <summary>The caller's shop (farmer) or throws.</summary>
    public static async Task<Shop> GetMyShopAsync(this ICoreService service, CancellationToken cancellationToken, bool requireApproved = false)
    {
        var shop = await service.Context.Shops.FirstOrDefaultAsync(s => s.OwnerUserId == service.CurrentUserId, cancellationToken)
                   ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
        if (requireApproved && shop.Status != ShopStatus.Active)
            throw new ForbiddenException(ErrorMessages.FarmerNotApproved);
        return shop;
    }

    /// <summary>The caller's rider profile or throws.</summary>
    public static async Task<RiderProfile> GetMyRiderAsync(this ICoreService service, CancellationToken cancellationToken, bool requireApproved = true)
    {
        var rider = await service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.UserId == service.CurrentUserId, cancellationToken)
                    ?? throw new NotFoundException(ErrorMessages.RiderProfileRequired);
        if (requireApproved && rider.VerificationStatus != VerificationStatus.Approved)
            throw new ForbiddenException(ErrorMessages.RiderNotApproved);
        return rider;
    }
}

public static class Otp
{
    public static string FourDigits() => RandomNumberGenerator.GetInt32(0, 10000).ToString("D4", CultureInfo.InvariantCulture);

    /// <summary>Four digits that are not <paramref name="other"/>, so that two codes of one order cannot be mixed up.</summary>
    public static string FourDigitsExcept(string other)
    {
        string code;
        do code = FourDigits(); while (code == other);
        return code;
    }
}

using System.Text.RegularExpressions;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Application.ApplicationLogic.ProductLogic;

/// <summary>
/// BR-77 product moderation. Every new or changed listing waits for an admin's check (<see cref="Product.ReviewedAt"/>
/// null), and listings whose text contains a banned term (setting <c>Catalog.BannedTerms</c>) are flagged for it.
/// Flags never hide a product on their own — an admin decides.
/// </summary>
public static class ProductModeration
{
    /// <summary>Puts the product back into the admin's review queue and recomputes its flags.</summary>
    public static void MarkChanged(Product product, string bannedTerms)
    {
        product.ReviewedAt = null;
        product.ReviewedBy = null;
        product.FlaggedTerms = FindBannedTerms(bannedTerms, product.Name, product.Description);
    }

    /// <summary>
    /// Banned terms found in the texts, comma-separated (null when none). English terms match whole words (plural "s" /
    /// "es" allowed), so "seaweed" or "heroine" are not hits; Bangla terms match at the start of a word, so suffixes such as
    /// "গাঁজার" are hits but "আমদানি" does not hit "মদ".
    /// </summary>
    public static string? FindBannedTerms(string bannedTerms, params string?[] texts)
    {
        var text = string.Join(" \n ", texts.Where(t => !string.IsNullOrWhiteSpace(t)));
        if (text.Length == 0 || string.IsNullOrWhiteSpace(bannedTerms)) return null;

        var hits = new List<string>();
        foreach (var term in bannedTerms.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var bangla = term.Any(c => c is >= '\u0980' and <= '\u09FF');
            var pattern = bangla
                ? $@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(term)}"
                : $@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(term).Replace(@"\ ", @"\s+")}(?:s|es)?(?![\p{{L}}\p{{M}}])";
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)))
                hits.Add(term);
        }

        if (hits.Count == 0) return null;
        var joined = string.Join(", ", hits);
        return joined.Length <= 300 ? joined : joined[..300];
    }
}

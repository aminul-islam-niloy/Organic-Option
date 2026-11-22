using Microsoft.AspNetCore.Http;

namespace OrganicOption.Shared.Localization;

/// <summary>Reads the language the app asks for: <c>X-Locale</c> header, else the first <c>Accept-Language</c> entry.</summary>
public static class RequestLocale
{
    public static string? From(HttpContext? context)
    {
        if (context is null) return null;
        var explicitLocale = context.Request.Headers["X-Locale"].ToString();
        if (!string.IsNullOrWhiteSpace(explicitLocale)) return explicitLocale.Trim();
        var header = context.Request.Headers.AcceptLanguage.ToString();
        return string.IsNullOrWhiteSpace(header) ? null : header.Split(',')[0].Split(';')[0].Trim();
    }

    public static bool IsBangla(HttpContext? context) =>
        From(context)?.StartsWith("bn", StringComparison.OrdinalIgnoreCase) == true;
}

/// <summary>Translates user-facing error messages (English source text) into the request language.</summary>
public interface IErrorMessageLocalizer
{
    string Localize(string message, string locale);
}

namespace OrganicOption.Domain.Common;

/// <summary>BR-130: a mobile number of Bangladesh is saved in one form, <c>+8801XXXXXXXXX</c>, however it was typed.</summary>
public static class PhoneNumbers
{
    /// <summary>The number in its one form; null when it is no mobile number of Bangladesh.</summary>
    public static string? Normalize(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return null;
        var digits = new List<char>(typed.Length);
        foreach (var c in typed.Trim())
        {
            if (char.IsAsciiDigit(c)) digits.Add(c);
            else if (c is >= '০' and <= '৯') digits.Add((char)('0' + (c - '০')));
            else if (c is not (' ' or '-' or '(' or ')' or '.' or '+' or '\u00A0')) return null;
        }
        var number = new string(digits.ToArray());
        if (number.StartsWith("00880", StringComparison.Ordinal)) number = number[4..];
        else if (number.StartsWith("880", StringComparison.Ordinal)) number = number[2..];
        return number.Length == 11 && number.StartsWith("01", StringComparison.Ordinal) && number[2] is >= '3' and <= '9' ? "+88" + number : null;
    }

    /// <summary>A number somebody can be called on: in the one form when it is one of ours, otherwise as it was typed.</summary>
    public static string? ForContact(string? typed) => string.IsNullOrWhiteSpace(typed) ? null : Normalize(typed) ?? typed.Trim();
}

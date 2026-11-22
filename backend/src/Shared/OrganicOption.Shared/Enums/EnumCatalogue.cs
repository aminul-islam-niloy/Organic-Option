using System.Collections.Concurrent;
using System.Reflection;
using System.Text;

namespace OrganicOption.Shared.Enums;

/// <summary>
/// English / Bangla label of an enum member (CodePack Studio style: option lists come from code catalogues with
/// labels in the caller's language — no enum tables in the database).
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class EnumLabelAttribute : Attribute
{
    public EnumLabelAttribute(string en, string bn)
    {
        En = en;
        Bn = bn;
    }

    public string En { get; }
    public string Bn { get; }
}

/// <summary>Marks an enum that is offered as a selection list by <c>GET api/Lookup/Options</c>.</summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class OptionSetAttribute : Attribute
{
    public OptionSetAttribute(string? name = null) => Name = name;

    /// <summary>Option-set key used by clients, e.g. <c>order_status</c>. Defaults to the snake_case enum name.</summary>
    public string? Name { get; }
}

/// <summary>One selectable value. <see cref="Value"/> is the snake_case wire/database value.</summary>
public sealed record OptionItem(string Value, string Label, int SortOrder);

public sealed record EnumMember(string Value, string LabelEn, string LabelBn, int SortOrder, object EnumValue);

public static class EnumCatalogue
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<EnumMember>> Cache = new();

    /// <summary>Members of <paramref name="enumType"/> with snake_case values and labels, in declaration order.</summary>
    public static IReadOnlyList<EnumMember> Members(Type enumType) => Cache.GetOrAdd(enumType, type =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select((field, index) =>
            {
                var label = field.GetCustomAttribute<EnumLabelAttribute>();
                var english = label?.En ?? Humanize(field.Name);
                return new EnumMember(SnakeCase.From(field.Name), english, label?.Bn ?? english, index + 1, field.GetValue(null)!);
            })
            .Where(m => !(type.IsDefined(typeof(FlagsAttribute)) && Convert.ToInt64(m.EnumValue) == 0))
            .ToList());

    public static IReadOnlyList<OptionItem> Options(Type enumType, string locale) =>
        Members(enumType)
            .Select(m => new OptionItem(m.Value, locale == "bn" ? m.LabelBn : m.LabelEn, m.SortOrder))
            .ToList();

    public static string OptionSetName(Type enumType) =>
        enumType.GetCustomAttribute<OptionSetAttribute>()?.Name ?? SnakeCase.From(enumType.Name);

    public static string Label<TEnum>(TEnum value, string locale) where TEnum : struct, Enum
    {
        var member = Members(typeof(TEnum)).FirstOrDefault(m => Equals(m.EnumValue, value));
        return member is null ? value.ToString() : locale == "bn" ? member.LabelBn : member.LabelEn;
    }

    private static string Humanize(string name)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) sb.Append(' ');
            sb.Append(i == 0 ? name[i] : char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }
}

public static class SnakeCase
{
    /// <summary>Same algorithm as the JSON enum converter (JsonNamingPolicy.SnakeCaseLower), so database and API values match.</summary>
    public static string From(string name) => System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
}

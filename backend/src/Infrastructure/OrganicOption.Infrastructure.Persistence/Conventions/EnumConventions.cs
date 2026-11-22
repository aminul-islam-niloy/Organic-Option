using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OrganicOption.Shared.Enums;

namespace OrganicOption.Infrastructure.Persistence.Conventions;

/// <summary>Stores an enum as its snake_case name (CodePack Studio convention).</summary>
public sealed class SnakeCaseEnumConverter<TEnum> : ValueConverter<TEnum, string> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> ToDb =
        EnumCatalogue.Members(typeof(TEnum)).ToDictionary(m => (TEnum)m.EnumValue, m => m.Value);

    private static readonly Dictionary<string, TEnum> FromDb =
        EnumCatalogue.Members(typeof(TEnum)).ToDictionary(m => m.Value, m => (TEnum)m.EnumValue);

    public SnakeCaseEnumConverter() : base(v => ToDb[v], v => FromDb[v]) { }
}

internal static class EnumConventions
{
    public const int MaxLength = 40;

    /// <summary>
    /// For every non-flags enum property: snake_case varchar + CHECK constraint with the allowed values.
    /// [Flags] enums keep the integer bitmask.
    /// </summary>
    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var table = entityType.GetTableName();
            if (table is null) continue;

            foreach (var property in entityType.GetProperties())
            {
                var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (!enumType.IsEnum || enumType.IsDefined(typeof(FlagsAttribute))) continue;

                var converterType = typeof(SnakeCaseEnumConverter<>).MakeGenericType(enumType);
                property.SetValueConverter((ValueConverter)Activator.CreateInstance(converterType)!);
                property.SetMaxLength(MaxLength);

                var column = property.GetColumnName(StoreObjectIdentifier.Table(table, entityType.GetSchema()));
                var values = string.Join(", ", EnumCatalogue.Members(enumType).Select(m => $"'{m.Value}'"));
                entityType.AddCheckConstraint($"CK_{table}_{column}", $"\"{column}\" IN ({values})");
            }
        }
    }
}

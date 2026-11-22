using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Common;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

internal static class Schemas
{
    public const string Identity = "identity";
    public const string Shop = "shop";
    public const string Catalog = "catalog";
    public const string Sales = "sales";
    public const string Delivery = "delivery";
    public const string Finance = "finance";
    public const string Content = "content";
    public const string Config = "config";
}

internal static class ConfigurationExtensions
{
    public const string GeographyPoint = "geography (point, 4326)";
    public const string QuantityType = "numeric(12,3)";

    /// <summary>Primary key with <c>gen_random_uuid()</c> default (reference: <c>ind.newguid()</c>).</summary>
    public static void HasGuidKey<T>(this EntityTypeBuilder<T> entity) where T : BaseEntity
    {
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
    }

    public static void ConfigureAudit<T>(this EntityTypeBuilder<T> entity) where T : class
    {
        entity.Property("CreatedBy").HasMaxLength(100);
        entity.Property("LastModifiedBy").HasMaxLength(100);
    }

    /// <summary>Address columns without a prefix (Division, District, Upazila, Area, AddressLine, PostCode).</summary>
    public static void HasPostalAddress<T>(this EntityTypeBuilder<T> entity,
        System.Linq.Expressions.Expression<Func<T, PostalAddress?>> property, string prefix = "") where T : class
    {
        entity.ComplexProperty(property, a =>
        {
            a.Property(p => p.Division).HasColumnName(prefix + "Division").HasMaxLength(100);
            a.Property(p => p.District).HasColumnName(prefix + "District").HasMaxLength(100);
            a.Property(p => p.Upazila).HasColumnName(prefix + "Upazila").HasMaxLength(100);
            a.Property(p => p.Area).HasColumnName(prefix + "Area").HasMaxLength(150);
            a.Property(p => p.AddressLine).HasColumnName(prefix + "AddressLine").HasMaxLength(300);
            a.Property(p => p.PostCode).HasColumnName(prefix + "PostCode").HasMaxLength(20);
        });
    }
}

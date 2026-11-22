using OrganicOption.Shared.Contracts;

namespace OrganicOption.Domain.Common;

/// <summary>The platform trades in Bangladeshi taka only (no multi-currency support).</summary>
public static class Currency
{
    public const string Code = "BDT";
    public const string Symbol = "\u09F3"; // ৳
}

public abstract class BaseEntity
{
    public Guid Id { get; set; }
}

/// <summary>Entity with audit columns and soft delete (the default for business tables).</summary>
public abstract class AuditableEntity : BaseEntity, IAuditableEntity, ISoftDelete
{
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public string? LastModifiedBy { get; set; }
    public DateTimeOffset? LastModifiedDateTime { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedDateTime { get; set; }
}

/// <summary>Entity with audit columns but no soft delete (ledgers, histories).</summary>
public abstract class AuditOnlyEntity : BaseEntity, IAuditableEntity
{
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public string? LastModifiedBy { get; set; }
    public DateTimeOffset? LastModifiedDateTime { get; set; }
}

/// <summary>Postal address (Bangladesh administrative levels). Mapped as an EF complex type.</summary>
public class PostalAddress
{
    public string? Division { get; set; }
    public string? District { get; set; }
    /// <summary>Upazila / Thana.</summary>
    public string? Upazila { get; set; }
    public string? Area { get; set; }
    public string? AddressLine { get; set; }
    public string? PostCode { get; set; }

    public override string ToString() =>
        string.Join(", ", new[] { AddressLine, Area, Upazila, District, Division, PostCode }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}

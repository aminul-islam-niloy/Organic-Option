using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;

namespace OrganicOption.Domain.Entities;

/// <summary>BR-96: a place in a village or an area where farmers bring packed goods and riders fetch them.</summary>
public class Hub : AuditOnlyEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public PostalAddress Address { get; set; } = new();
    public Point Location { get; set; } = null!;
    /// <summary>Open every day from … until … (Bangladesh time).</summary>
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
    /// <summary>How to find it, who is there.</summary>
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Shop> Shops { get; set; } = new List<Shop>();
}

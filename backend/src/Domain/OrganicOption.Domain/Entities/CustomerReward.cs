using OrganicOption.Domain.Common;

namespace OrganicOption.Domain.Entities;

/// <summary>BR-93: a customer's invitation code, who invited them, and the card for frequent orders. One row per customer.</summary>
public class CustomerReward : AuditOnlyEntity
{
    public Guid CustomerId { get; set; }
    public UserProfile? Customer { get; set; }
    public string ReferralCode { get; set; } = string.Empty;
    public Guid? InvitedById { get; set; }
    public DateTimeOffset? InvitedAt { get; set; }
    /// <summary>The first order that counts was looked at; the invitation gives nothing more after that.</summary>
    public DateTimeOffset? InviteRewardedAt { get; set; }
    /// <summary>What the person who invited this customer got.</summary>
    public decimal InviterBonus { get; set; }
    /// <summary>What this customer got as the invited friend.</summary>
    public decimal FriendBonus { get; set; }
    /// <summary>Orders on the card since the last bonus.</summary>
    public int Stamps { get; set; }
    public decimal StampBonusTotal { get; set; }
}

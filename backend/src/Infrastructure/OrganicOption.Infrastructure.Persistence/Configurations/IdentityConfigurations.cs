using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> entity)
    {
        entity.ToTable("UserProfiles", Schemas.Identity);
        entity.HasKey(e => e.Id); // = Keycloak user id, no default
        entity.ConfigureAudit();
        entity.Property(e => e.UserName).IsRequired().HasMaxLength(256);
        entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
        entity.Property(e => e.FirstName).IsRequired().HasMaxLength(100);
        entity.Property(e => e.LastName).IsRequired().HasMaxLength(100);
        entity.Property(e => e.PhoneNumber).HasMaxLength(30);
        entity.Property(e => e.AvatarUrl).HasMaxLength(1000);
        entity.Property(e => e.Locale).IsRequired().HasMaxLength(5).HasDefaultValue("en");
        entity.Property(e => e.Location).HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.Ignore(e => e.FullName);
        // An account with a phone number only has no e-mail; a number belongs to one account once a code proved it (BR-130).
        entity.HasIndex(e => e.Email).IsUnique().HasFilter("\"IsDeleted\" = false AND \"Email\" <> ''");
        entity.HasIndex(e => e.PhoneNumber).IsUnique().HasFilter("\"IsDeleted\" = false AND \"PhoneVerifiedAt\" IS NOT NULL");
        entity.Property(e => e.SmsChoice).HasDefaultValue(SmsChoice.WhenNeeded).HasSentinel((SmsChoice)0);
        entity.HasIndex(e => new { e.Status, e.Roles });

        entity.HasOne(e => e.FarmerProfile).WithOne(f => f.User).HasForeignKey<FarmerProfile>(f => f.UserId);
        entity.HasOne(e => e.RiderProfile).WithOne(r => r.User).HasForeignKey<RiderProfile>(r => r.UserId);
    }
}

public class UserAddressConfiguration : IEntityTypeConfiguration<UserAddress>
{
    public void Configure(EntityTypeBuilder<UserAddress> entity)
    {
        entity.ToTable("UserAddresses", Schemas.Identity);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.RecipientName).IsRequired().HasMaxLength(150);
        entity.Property(e => e.PhoneNumber).IsRequired().HasMaxLength(30);
        entity.HasPostalAddress(e => e.Address);
        entity.Property(e => e.Location).IsRequired().HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.HasOne(e => e.User).WithMany(u => u.Addresses).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.IsDefault });
    }
}

public class UserDeviceConfiguration : IEntityTypeConfiguration<UserDevice>
{
    public void Configure(EntityTypeBuilder<UserDevice> entity)
    {
        entity.ToTable("UserDevices", Schemas.Identity);
        entity.HasKey(e => e.Id); // client-generated id
        entity.ConfigureAudit();
        entity.Property(e => e.Platform).IsRequired().HasMaxLength(20);
        entity.Property(e => e.DeviceName).HasMaxLength(150);
        entity.Property(e => e.OsVersion).HasMaxLength(50);
        entity.Property(e => e.AppVersion).IsRequired().HasMaxLength(50);
        entity.Property(e => e.PushProvider).IsRequired().HasMaxLength(20);
        entity.Property(e => e.PushToken).HasMaxLength(4096);
        entity.Property(e => e.Locale).IsRequired().HasMaxLength(5);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.AppType }).HasFilter("\"RevokedAt\" IS NULL");
        entity.HasIndex(e => e.PushToken);
    }
}

public class UserActionTokenConfiguration : IEntityTypeConfiguration<UserActionToken>
{
    public void Configure(EntityTypeBuilder<UserActionToken> entity)
    {
        entity.ToTable("UserActionTokens", Schemas.Identity);
        entity.HasGuidKey();
        entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.TokenHash).IsUnique();
        entity.HasIndex(e => new { e.UserId, e.Purpose }).HasFilter("\"UsedAt\" IS NULL");
        entity.HasIndex(e => e.ExpiresAt, "BRIN_UserActionTokens_ExpiresAt").HasMethod("brin");
    }
}

public class PhoneCodeConfiguration : IEntityTypeConfiguration<PhoneCode>
{
    public void Configure(EntityTypeBuilder<PhoneCode> entity)
    {
        entity.ToTable("PhoneCodes", Schemas.Identity);
        entity.HasGuidKey();
        entity.Property(e => e.PhoneNumber).IsRequired().HasMaxLength(20);
        entity.Property(e => e.CodeHash).IsRequired().HasMaxLength(64);
        entity.Property(e => e.KeyHash).HasMaxLength(64);
        entity.Property(e => e.IpAddress).HasMaxLength(64);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.PhoneNumber, e.CreatedDateTime });
        entity.HasIndex(e => new { e.IpAddress, e.CreatedDateTime });
        entity.HasIndex(e => e.KeyHash).IsUnique();
    }
}

public class UserLoginLogConfiguration : IEntityTypeConfiguration<UserLoginLog>
{
    public void Configure(EntityTypeBuilder<UserLoginLog> entity)
    {
        entity.ToTable("UserLoginLogs", Schemas.Identity);
        entity.HasGuidKey();
        entity.Property(e => e.IpAddress).HasMaxLength(64);
        entity.Property(e => e.UserAgent).HasMaxLength(500);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.LoggedInAt });
        entity.HasIndex(e => e.LoggedInAt, "BRIN_UserLoginLogs_LoggedInAt").HasMethod("brin");
    }
}

public class SyncOperationConfiguration : IEntityTypeConfiguration<SyncOperation>
{
    public void Configure(EntityTypeBuilder<SyncOperation> entity)
    {
        entity.ToTable("SyncOperations", Schemas.Identity);
        entity.HasKey(e => e.OperationId);
        entity.Property(e => e.OperationId).ValueGeneratedNever(); // the phone makes it
        entity.Property(e => e.DeviceId).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Message).HasMaxLength(1000);
        entity.Property(e => e.Current).HasColumnType("jsonb");
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.ReceivedAt });
        entity.HasIndex(e => e.ReceivedAt, "BRIN_SyncOperations_ReceivedAt").HasMethod("brin");
    }
}

public class ProfileChangeConfiguration : IEntityTypeConfiguration<ProfileChange>
{
    public void Configure(EntityTypeBuilder<ProfileChange> entity)
    {
        entity.ToTable("ProfileChanges", Schemas.Identity);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.RejectionReason).HasMaxLength(1000);
        entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
        // A newer change replaces the one that still waits.
        entity.HasIndex(e => new { e.UserId, e.Party }, "UX_ProfileChanges_UserId_Party_Open").IsUnique().HasFilter("\"Status\" = 'pending'");
    }
}

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'config') THEN
        CREATE SCHEMA config;
    END IF;
END $EF$;
CREATE TABLE IF NOT EXISTS config."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'content') THEN
            CREATE SCHEMA content;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'sales') THEN
            CREATE SCHEMA sales;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'finance') THEN
            CREATE SCHEMA finance;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'delivery') THEN
            CREATE SCHEMA delivery;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'config') THEN
            CREATE SCHEMA config;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'shop') THEN
            CREATE SCHEMA shop;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'catalog') THEN
            CREATE SCHEMA catalog;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'identity') THEN
            CREATE SCHEMA identity;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE EXTENSION IF NOT EXISTS pg_trgm;
    CREATE EXTENSION IF NOT EXISTS postgis;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE SEQUENCE sales."OrderNoSeq" START WITH 1 INCREMENT BY 1 NO CYCLE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE config."DeliveryChargeRules" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RuleType" character varying(40) NOT NULL,
        "DeliveryClass" character varying(40),
        "UpToValue" numeric(12,3),
        "Charge" numeric(18,2) NOT NULL,
        "IsPerUnit" boolean NOT NULL,
        "SortOrder" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        CONSTRAINT "PK_DeliveryChargeRules" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_DeliveryChargeRules_DeliveryClass" CHECK ("DeliveryClass" IN ('standard', 'fruits', 'liquid', 'livestock')),
        CONSTRAINT "CK_DeliveryChargeRules_RuleType" CHECK ("RuleType" IN ('distance', 'quantity'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE config."PlatformSettings" (
        "Key" character varying(100) NOT NULL,
        "Value" character varying(1000) NOT NULL,
        "ValueType" character varying(40) NOT NULL,
        "Description" character varying(500),
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_PlatformSettings" PRIMARY KEY ("Key"),
        CONSTRAINT "CK_PlatformSettings_ValueType" CHECK ("ValueType" IN ('string', 'integer', 'decimal', 'boolean'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE catalog."ProductCategories" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Name" character varying(100) NOT NULL,
        "NameBn" character varying(100),
        "Slug" character varying(120) NOT NULL,
        "IconUrl" character varying(1000),
        "DeliveryClass" character varying(40) NOT NULL,
        "SortOrder" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ProductCategories" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ProductCategories_DeliveryClass" CHECK ("DeliveryClass" IN ('standard', 'fruits', 'liquid', 'livestock'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE catalog."ProductTags" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Name" character varying(100) NOT NULL,
        "Slug" character varying(120) NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ProductTags" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE identity."UserProfiles" (
        "Id" uuid NOT NULL,
        "UserName" character varying(256) NOT NULL,
        "Email" character varying(256) NOT NULL,
        "FirstName" character varying(100) NOT NULL,
        "LastName" character varying(100) NOT NULL,
        "PhoneNumber" character varying(30),
        "AvatarUrl" character varying(1000),
        "DateOfBirth" date,
        "Locale" character varying(5) NOT NULL DEFAULT 'en',
        "Roles" integer NOT NULL,
        "Status" character varying(40) NOT NULL,
        "LastLoginAt" timestamp with time zone,
        "EmailVerifiedAt" timestamp with time zone,
        "Location" geography (point, 4326),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_UserProfiles" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_UserProfiles_Status" CHECK ("Status" IN ('active', 'suspended', 'deactivated'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE content."MarketPrices" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "CategoryId" uuid,
        "ProductName" character varying(150) NOT NULL,
        "ProductNameBn" character varying(150),
        "Unit" character varying(40) NOT NULL,
        "MinPrice" numeric(18,2) NOT NULL,
        "MaxPrice" numeric(18,2) NOT NULL,
        "Market" character varying(150),
        "EffectiveDate" date NOT NULL,
        "Note" character varying(500),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_MarketPrices" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_MarketPrices_Range" CHECK ("MinPrice" >= 0 AND "MinPrice" <= "MaxPrice"),
        CONSTRAINT "CK_MarketPrices_Unit" CHECK ("Unit" IN ('item', 'kg', 'gram', 'liter', 'dozen')),
        CONSTRAINT "FK_MarketPrices_ProductCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES catalog."ProductCategories" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE content."BlogPosts" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Title" character varying(250) NOT NULL,
        "Slug" character varying(280) NOT NULL,
        "Summary" character varying(1000) NOT NULL,
        "Content" text NOT NULL,
        "CoverImageUrl" character varying(1000),
        "Category" character varying(40) NOT NULL,
        "Audience" integer NOT NULL,
        "Status" character varying(40) NOT NULL,
        "AuthorId" uuid NOT NULL,
        "PublishedAt" timestamp with time zone,
        "ViewCount" integer NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_BlogPosts" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_BlogPosts_Category" CHECK ("Category" IN ('farming_tips', 'farmer_aid', 'rider_guide', 'news', 'health')),
        CONSTRAINT "CK_BlogPosts_Status" CHECK ("Status" IN ('draft', 'published', 'archived')),
        CONSTRAINT "FK_BlogPosts_UserProfiles_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE shop."FarmerProfiles" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "NationalId" character varying(30),
        "FarmName" character varying(200),
        "FarmingExperienceYears" integer,
        "VerificationStatus" character varying(40) NOT NULL,
        "ReviewedBy" uuid,
        "ReviewedAt" timestamp with time zone,
        "RejectionReason" character varying(1000),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_FarmerProfiles" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_FarmerProfiles_VerificationStatus" CHECK ("VerificationStatus" IN ('pending', 'approved', 'rejected', 'suspended')),
        CONSTRAINT "FK_FarmerProfiles_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE content."Notifications" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "Type" character varying(40) NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Message" character varying(1000) NOT NULL,
        "ReferenceType" character varying(50),
        "ReferenceId" uuid,
        "Route" character varying(300),
        "Data" jsonb,
        "IsRead" boolean NOT NULL,
        "ReadAt" timestamp with time zone,
        "PushedAt" timestamp with time zone,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Notifications" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')),
        CONSTRAINT "FK_Notifications_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."Orders" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderNo" character varying(30) NOT NULL,
        "CustomerId" uuid NOT NULL,
        "Status" character varying(40) NOT NULL,
        "PaymentMethod" character varying(40) NOT NULL,
        "PaymentStatus" character varying(40) NOT NULL,
        "RecipientName" character varying(150) NOT NULL,
        "RecipientPhone" character varying(30) NOT NULL,
        "RecipientEmail" character varying(256),
        "DeliveryLocation" geography (point, 4326) NOT NULL,
        "Subtotal" numeric(18,2) NOT NULL,
        "DiscountTotal" numeric(18,2) NOT NULL,
        "DeliveryCharge" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "CustomerNote" character varying(1000),
        "DeliveryOtp" character varying(6) NOT NULL,
        "PlacedAt" timestamp with time zone NOT NULL,
        "CancelledAt" timestamp with time zone,
        "CancelReason" character varying(500),
        "DeliveredAt" timestamp with time zone,
        "DispatchAttempts" integer NOT NULL,
        "LastDispatchAt" timestamp with time zone,
        "AddressLine" character varying(300),
        "Area" character varying(150),
        "District" character varying(100),
        "Division" character varying(100),
        "PostCode" character varying(20),
        "Upazila" character varying(100),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Orders" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Orders_Amounts" CHECK ("Subtotal" >= 0 AND "DiscountTotal" >= 0 AND "DeliveryCharge" >= 0 AND "Total" >= 0),
        CONSTRAINT "CK_Orders_PaymentMethod" CHECK ("PaymentMethod" IN ('cash_on_delivery', 'card', 'mobile_banking')),
        CONSTRAINT "CK_Orders_PaymentStatus" CHECK ("PaymentStatus" IN ('unpaid', 'paid', 'refunded', 'failed', 'refund_pending')),
        CONSTRAINT "CK_Orders_Status" CHECK ("Status" IN ('pending_payment', 'placed', 'rider_assigned', 'on_delivery', 'delivered', 'cancelled', 'delivery_failed')),
        CONSTRAINT "FK_Orders_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE delivery."RiderProfiles" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "NationalId" character varying(30),
        "DrivingLicenseNo" character varying(50),
        "DateOfBirth" date,
        "PhoneNumber" character varying(30) NOT NULL,
        "VerificationStatus" character varying(40) NOT NULL,
        "ReviewedBy" uuid,
        "ReviewedAt" timestamp with time zone,
        "RejectionReason" character varying(1000),
        "IsOnShift" boolean NOT NULL,
        "VehicleType" character varying(40) NOT NULL,
        "BagType" character varying(40) NOT NULL,
        "CurrentLocation" geography (point, 4326),
        "LastLocationAt" timestamp with time zone,
        "AverageRating" numeric(3,2) NOT NULL,
        "CompletedDeliveries" integer NOT NULL,
        "AddressLine" character varying(300),
        "Area" character varying(150),
        "District" character varying(100),
        "Division" character varying(100),
        "PostCode" character varying(20),
        "Upazila" character varying(100),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_RiderProfiles" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_RiderProfiles_BagType" CHECK ("BagType" IN ('medium', 'large', 'container')),
        CONSTRAINT "CK_RiderProfiles_VehicleType" CHECK ("VehicleType" IN ('bicycle', 'motorcycle', 'van', 'truck', 'car', 'boat', 'other')),
        CONSTRAINT "CK_RiderProfiles_VerificationStatus" CHECK ("VerificationStatus" IN ('pending', 'approved', 'rejected', 'suspended')),
        CONSTRAINT "FK_RiderProfiles_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE shop."Shops" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OwnerUserId" uuid NOT NULL,
        "Name" character varying(150) NOT NULL,
        "Slug" character varying(180) NOT NULL,
        "Description" character varying(2000),
        "CoverImageUrl" character varying(1000),
        "LogoUrl" character varying(1000),
        "ContactPhone" character varying(30) NOT NULL,
        "IsOpen" boolean NOT NULL,
        "Status" character varying(40) NOT NULL,
        "Location" geography (point, 4326) NOT NULL,
        "AverageRating" numeric(3,2) NOT NULL,
        "ReviewCount" integer NOT NULL,
        "TotalSoldQuantity" numeric(12,3) NOT NULL,
        "LastSoldAt" timestamp with time zone,
        "AddressLine" character varying(300),
        "Area" character varying(150),
        "District" character varying(100),
        "Division" character varying(100),
        "PostCode" character varying(20),
        "Upazila" character varying(100),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Shops" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Shops_Status" CHECK ("Status" IN ('pending_approval', 'active', 'suspended', 'closed')),
        CONSTRAINT "FK_Shops_UserProfiles_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE identity."UserActionTokens" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "Purpose" character varying(40) NOT NULL,
        "AppType" character varying(40) NOT NULL,
        "TokenHash" character varying(64) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "UsedAt" timestamp with time zone,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_UserActionTokens" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_UserActionTokens_AppType" CHECK ("AppType" IN ('customer', 'farmer', 'rider', 'admin')),
        CONSTRAINT "CK_UserActionTokens_Purpose" CHECK ("Purpose" IN ('verify_email', 'reset_password')),
        CONSTRAINT "FK_UserActionTokens_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE identity."UserAddresses" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "Label" character varying(40) NOT NULL,
        "RecipientName" character varying(150) NOT NULL,
        "PhoneNumber" character varying(30) NOT NULL,
        "Location" geography (point, 4326) NOT NULL,
        "IsDefault" boolean NOT NULL,
        "AddressLine" character varying(300),
        "Area" character varying(150),
        "District" character varying(100),
        "Division" character varying(100),
        "PostCode" character varying(20),
        "Upazila" character varying(100),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_UserAddresses" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_UserAddresses_Label" CHECK ("Label" IN ('home', 'work', 'other')),
        CONSTRAINT "FK_UserAddresses_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE identity."UserDevices" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "AppType" character varying(40) NOT NULL,
        "Platform" character varying(20) NOT NULL,
        "DeviceName" character varying(150),
        "OsVersion" character varying(50),
        "AppVersion" character varying(50) NOT NULL,
        "PushProvider" character varying(20) NOT NULL,
        "PushToken" character varying(4096),
        "Locale" character varying(5) NOT NULL,
        "LastSeenAt" timestamp with time zone,
        "RevokedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_UserDevices" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_UserDevices_AppType" CHECK ("AppType" IN ('customer', 'farmer', 'rider', 'admin')),
        CONSTRAINT "FK_UserDevices_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE identity."UserLoginLogs" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "AppType" character varying(40) NOT NULL,
        "IpAddress" character varying(64),
        "UserAgent" character varying(500),
        "LoggedInAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_UserLoginLogs" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_UserLoginLogs_AppType" CHECK ("AppType" IN ('customer', 'farmer', 'rider', 'admin')),
        CONSTRAINT "FK_UserLoginLogs_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE finance."Wallets" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OwnerUserId" uuid,
        "OwnerType" character varying(40) NOT NULL,
        "Balance" numeric(18,2) NOT NULL,
        "CashInHand" numeric(18,2) NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Wallets" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Wallets_Balance" CHECK ("Balance" >= 0),
        CONSTRAINT "CK_Wallets_CashInHand" CHECK ("CashInHand" >= 0),
        CONSTRAINT "CK_Wallets_OwnerType" CHECK ("OwnerType" IN ('farmer', 'rider', 'platform')),
        CONSTRAINT "FK_Wallets_UserProfiles_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE content."Feedbacks" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid,
        "Name" character varying(150) NOT NULL,
        "Email" character varying(256) NOT NULL,
        "Subject" character varying(250),
        "Message" character varying(4000) NOT NULL,
        "Type" character varying(40) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "OrderId" uuid,
        "AdminResponse" character varying(4000),
        "RespondedBy" uuid,
        "RespondedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Feedbacks" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Feedbacks_Status" CHECK ("Status" IN ('new', 'in_review', 'resolved')),
        CONSTRAINT "CK_Feedbacks_Type" CHECK ("Type" IN ('general', 'complaint', 'suggestion', 'bug')),
        CONSTRAINT "FK_Feedbacks_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_Feedbacks_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."OrderStatusHistories" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "FromStatus" character varying(40),
        "ToStatus" character varying(40) NOT NULL,
        "ChangedBy" character varying(100),
        "Note" character varying(500),
        "ChangedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_OrderStatusHistories" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderStatusHistories_FromStatus" CHECK ("FromStatus" IN ('pending_payment', 'placed', 'rider_assigned', 'on_delivery', 'delivered', 'cancelled', 'delivery_failed')),
        CONSTRAINT "CK_OrderStatusHistories_ToStatus" CHECK ("ToStatus" IN ('pending_payment', 'placed', 'rider_assigned', 'on_delivery', 'delivered', 'cancelled', 'delivery_failed')),
        CONSTRAINT "FK_OrderStatusHistories_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."Payments" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "Method" character varying(40) NOT NULL,
        "Provider" character varying(40) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "ProviderSessionId" character varying(255),
        "ProviderPaymentId" character varying(255),
        "CheckoutUrl" character varying(2000),
        "PaidAt" timestamp with time zone,
        "FailureReason" character varying(1000),
        "RawResponse" jsonb,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Payments" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Payments_Method" CHECK ("Method" IN ('cash_on_delivery', 'card', 'mobile_banking')),
        CONSTRAINT "CK_Payments_Provider" CHECK ("Provider" IN ('cash', 'stripe', 'ssl_commerz')),
        CONSTRAINT "CK_Payments_Status" CHECK ("Status" IN ('pending', 'succeeded', 'failed', 'cancelled', 'refunded')),
        CONSTRAINT "FK_Payments_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE delivery."Deliveries" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "RiderId" uuid NOT NULL,
        "Status" character varying(40) NOT NULL,
        "AssignedAt" timestamp with time zone NOT NULL,
        "PickedUpAt" timestamp with time zone,
        "DeliveredAt" timestamp with time zone,
        "DistanceKm" double precision NOT NULL,
        "DeliveryFee" numeric(18,2) NOT NULL,
        "RiderEarning" numeric(18,2) NOT NULL,
        "CashToCollect" numeric(18,2) NOT NULL,
        "CashCollected" numeric(18,2) NOT NULL,
        "FailureReason" character varying(500),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Deliveries" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Deliveries_Status" CHECK ("Status" IN ('assigned', 'picked_up', 'delivered', 'failed', 'cancelled')),
        CONSTRAINT "FK_Deliveries_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_Deliveries_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE delivery."DeliveryOffers" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "RiderId" uuid NOT NULL,
        "Status" character varying(40) NOT NULL,
        "OfferedAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RespondedAt" timestamp with time zone,
        "DistanceToShopKm" double precision NOT NULL,
        "EstimatedEarning" numeric(18,2) NOT NULL,
        "EstimatedMinutes" integer NOT NULL,
        CONSTRAINT "PK_DeliveryOffers" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_DeliveryOffers_Status" CHECK ("Status" IN ('pending', 'accepted', 'declined', 'expired', 'cancelled')),
        CONSTRAINT "FK_DeliveryOffers_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_DeliveryOffers_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE delivery."RiderShifts" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RiderId" uuid NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone,
        "VehicleType" character varying(40) NOT NULL,
        "BagType" character varying(40) NOT NULL,
        "StartLocation" geography (point, 4326),
        CONSTRAINT "PK_RiderShifts" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_RiderShifts_BagType" CHECK ("BagType" IN ('medium', 'large', 'container')),
        CONSTRAINT "CK_RiderShifts_VehicleType" CHECK ("VehicleType" IN ('bicycle', 'motorcycle', 'van', 'truck', 'car', 'boat', 'other')),
        CONSTRAINT "FK_RiderShifts_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE shop."FavoriteShops" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_FavoriteShops" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FavoriteShops_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_FavoriteShops_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE catalog."Products" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid NOT NULL,
        "CategoryId" uuid NOT NULL,
        "TagId" uuid,
        "Name" character varying(200) NOT NULL,
        "Description" character varying(4000),
        "Unit" character varying(40) NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "DiscountPercent" numeric(5,2) NOT NULL,
        "StockQuantity" numeric(12,3) NOT NULL,
        "SoldQuantity" numeric(12,3) NOT NULL,
        "MinOrderQuantity" numeric(12,3) NOT NULL,
        "IsAvailable" boolean NOT NULL,
        "RequiresPreservation" boolean NOT NULL,
        "HarvestedAt" timestamp with time zone,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "Campaigns" integer NOT NULL,
        "PrimaryImageUrl" character varying(1000),
        "Status" character varying(40) NOT NULL,
        "LastSoldAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Products" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Products_DiscountPercent" CHECK ("DiscountPercent" >= 0 AND "DiscountPercent" <= 90),
        CONSTRAINT "CK_Products_Status" CHECK ("Status" IN ('active', 'hidden', 'expired', 'blocked')),
        CONSTRAINT "CK_Products_StockQuantity" CHECK ("StockQuantity" >= 0),
        CONSTRAINT "CK_Products_Unit" CHECK ("Unit" IN ('item', 'kg', 'gram', 'liter', 'dozen')),
        CONSTRAINT "CK_Products_UnitPrice" CHECK ("UnitPrice" >= 0),
        CONSTRAINT "FK_Products_ProductCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES catalog."ProductCategories" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Products_ProductTags_TagId" FOREIGN KEY ("TagId") REFERENCES catalog."ProductTags" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_Products_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."ShopOrders" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "Status" character varying(40) NOT NULL,
        "Subtotal" numeric(18,2) NOT NULL,
        "DiscountTotal" numeric(18,2) NOT NULL,
        "DeliveryCharge" numeric(18,2) NOT NULL,
        "DistanceKm" double precision NOT NULL,
        "CommissionAmount" numeric(18,2) NOT NULL,
        "FarmerEarning" numeric(18,2) NOT NULL,
        "ReleasedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ShopOrders" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ShopOrders_Status" CHECK ("Status" IN ('pending', 'preparing', 'ready_for_pickup', 'released', 'delivered', 'cancelled')),
        CONSTRAINT "FK_ShopOrders_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ShopOrders_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE shop."ShopReviews" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid NOT NULL,
        "CustomerId" uuid NOT NULL,
        "OrderId" uuid,
        "Rating" integer NOT NULL,
        "Comment" character varying(1000),
        "IsHidden" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ShopReviews" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ShopReviews_Rating" CHECK ("Rating" BETWEEN 1 AND 5),
        CONSTRAINT "FK_ShopReviews_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_ShopReviews_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ShopReviews_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE finance."CashDeposits" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "WalletId" uuid NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Method" character varying(40) NOT NULL,
        "Reference" character varying(100),
        "Status" character varying(40) NOT NULL,
        "ConfirmedBy" uuid,
        "ConfirmedAt" timestamp with time zone,
        "Note" character varying(500),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_CashDeposits" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_CashDeposits_Amount" CHECK ("Amount" > 0),
        CONSTRAINT "CK_CashDeposits_Method" CHECK ("Method" IN ('bkash', 'nagad', 'rocket', 'bank_transfer', 'cash')),
        CONSTRAINT "CK_CashDeposits_Status" CHECK ("Status" IN ('pending', 'confirmed', 'rejected')),
        CONSTRAINT "FK_CashDeposits_Wallets_WalletId" FOREIGN KEY ("WalletId") REFERENCES finance."Wallets" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE finance."WalletTransactions" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "WalletId" uuid NOT NULL,
        "Type" character varying(40) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "CashInHandChange" numeric(18,2) NOT NULL,
        "BalanceAfter" numeric(18,2) NOT NULL,
        "CashInHandAfter" numeric(18,2) NOT NULL,
        "ReferenceType" character varying(50),
        "ReferenceId" uuid,
        "Description" character varying(500),
        "OccurredAt" timestamp with time zone NOT NULL,
        "CreatedBy" character varying(100),
        CONSTRAINT "PK_WalletTransactions" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment')),
        CONSTRAINT "FK_WalletTransactions_Wallets_WalletId" FOREIGN KEY ("WalletId") REFERENCES finance."Wallets" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE finance."WithdrawalRequests" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "WalletId" uuid NOT NULL,
        "RequestedBy" uuid NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Method" character varying(40) NOT NULL,
        "AccountNumber" character varying(50) NOT NULL,
        "AccountName" character varying(150),
        "Status" character varying(40) NOT NULL,
        "ReviewedBy" uuid,
        "ReviewedAt" timestamp with time zone,
        "PaidAt" timestamp with time zone,
        "TransactionReference" character varying(100),
        "RejectionReason" character varying(500),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_WithdrawalRequests" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_WithdrawalRequests_Amount" CHECK ("Amount" > 0),
        CONSTRAINT "CK_WithdrawalRequests_Method" CHECK ("Method" IN ('bkash', 'nagad', 'rocket', 'bank_transfer', 'cash')),
        CONSTRAINT "CK_WithdrawalRequests_Status" CHECK ("Status" IN ('pending', 'approved', 'paid', 'rejected', 'cancelled')),
        CONSTRAINT "FK_WithdrawalRequests_UserProfiles_RequestedBy" FOREIGN KEY ("RequestedBy") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_WithdrawalRequests_Wallets_WalletId" FOREIGN KEY ("WalletId") REFERENCES finance."Wallets" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."CartItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "CustomerId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "Quantity" numeric(12,3) NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_CartItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_CartItems_Quantity" CHECK ("Quantity" > 0),
        CONSTRAINT "FK_CartItems_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_CartItems_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE catalog."ProductImages" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ProductId" uuid NOT NULL,
        "Url" character varying(1000) NOT NULL,
        "SortOrder" integer NOT NULL,
        CONSTRAINT "PK_ProductImages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ProductImages_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE sales."OrderItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "ShopOrderId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "ProductName" character varying(200) NOT NULL,
        "ProductImageUrl" character varying(1000),
        "Unit" character varying(40) NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "DiscountPercent" numeric(5,2) NOT NULL,
        "Quantity" numeric(12,3) NOT NULL,
        "LineTotal" numeric(18,2) NOT NULL,
        "RequiresPreservation" boolean NOT NULL,
        CONSTRAINT "PK_OrderItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderItems_Quantity" CHECK ("Quantity" > 0),
        CONSTRAINT "CK_OrderItems_Unit" CHECK ("Unit" IN ('item', 'kg', 'gram', 'liter', 'dozen')),
        CONSTRAINT "FK_OrderItems_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderItems_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_OrderItems_ShopOrders_ShopOrderId" FOREIGN KEY ("ShopOrderId") REFERENCES sales."ShopOrders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE TABLE catalog."StockMovements" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ProductId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "Type" character varying(40) NOT NULL,
        "Quantity" numeric(12,3) NOT NULL,
        "UnitPrice" numeric(18,2),
        "ShopOrderId" uuid,
        "Note" character varying(500),
        "OccurredAt" timestamp with time zone NOT NULL,
        "CreatedBy" character varying(100),
        CONSTRAINT "PK_StockMovements" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_StockMovements_Type" CHECK ("Type" IN ('restock', 'sale', 'sale_cancelled', 'adjustment', 'expired')),
        CONSTRAINT "FK_StockMovements_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_StockMovements_ShopOrders_ShopOrderId" FOREIGN KEY ("ShopOrderId") REFERENCES sales."ShopOrders" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_StockMovements_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000001dc-0005-0000-0000-000000000000', 50.0, NULL, TRUE, FALSE, 'distance', 1, 5.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000001dc-000a-0000-0000-000000000000', 100.0, NULL, TRUE, FALSE, 'distance', 2, 10.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000001dc-0014-0000-0000-000000000000', 150.0, NULL, TRUE, FALSE, 'distance', 3, 20.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000001dc-0032-0000-0000-000000000000', 200.0, NULL, TRUE, FALSE, 'distance', 4, 50.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000001dc-ffff-ffff-ffff-ff7f00000000', 300.0, NULL, TRUE, FALSE, 'distance', 5, NULL);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-0005-0000-0000-000000000000', 0.0, 'standard', TRUE, FALSE, 'quantity', 6, 5.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-0028-0000-0000-000000000000', 50.0, 'standard', TRUE, FALSE, 'quantity', 7, 40.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-0064-0000-0000-000000000000', 100.0, 'standard', TRUE, FALSE, 'quantity', 8, 100.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-01f4-0000-0000-000000000000', 200.0, 'standard', TRUE, FALSE, 'quantity', 9, 500.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-03e8-0000-0000-000000000000', 400.0, 'standard', TRUE, FALSE, 'quantity', 10, 1000.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000102dc-ffff-ffff-ffff-ff7f00000000', 600.0, 'standard', TRUE, FALSE, 'quantity', 11, NULL);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-0005-0000-0000-000000000000', 0.0, 'fruits', TRUE, FALSE, 'quantity', 12, 5.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-0028-0000-0000-000000000000', 50.0, 'fruits', TRUE, FALSE, 'quantity', 13, 40.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-0064-0000-0000-000000000000', 100.0, 'fruits', TRUE, FALSE, 'quantity', 14, 100.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-01f4-0000-0000-000000000000', 200.0, 'fruits', TRUE, FALSE, 'quantity', 15, 500.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-03e8-0000-0000-000000000000', 400.0, 'fruits', TRUE, FALSE, 'quantity', 16, 1000.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000202dc-ffff-ffff-ffff-ff7f00000000', 600.0, 'fruits', TRUE, FALSE, 'quantity', 17, NULL);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-0005-0000-0000-000000000000', 0.0, 'liquid', TRUE, FALSE, 'quantity', 18, 5.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-0028-0000-0000-000000000000', 50.0, 'liquid', TRUE, FALSE, 'quantity', 19, 40.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-0064-0000-0000-000000000000', 100.0, 'liquid', TRUE, FALSE, 'quantity', 20, 100.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-01f4-0000-0000-000000000000', 300.0, 'liquid', TRUE, FALSE, 'quantity', 21, 500.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-03e8-0000-0000-000000000000', 500.0, 'liquid', TRUE, FALSE, 'quantity', 22, 1000.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000302dc-ffff-ffff-ffff-ff7f00000000', 800.0, 'liquid', TRUE, FALSE, 'quantity', 23, NULL);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000402dc-ffff-ffff-ffff-ff7f00000000', 1000.0, 'livestock', TRUE, TRUE, 'quantity', 24, NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Commission.FarmerPercent', 'Platform commission on product subtotal (%)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Commission.RiderSharePercent', 'Share of the delivery charge paid to the rider (%)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '100', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.RequireOtp', 'Rider must enter the customer''s delivery OTP', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'false', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.AverageSpeedKmh', 'Average rider speed for ETA (km/h)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.HandlingMinutes', 'Handling minutes added to ETA', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '7', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.LocationFreshMinutes', 'Rider location older than this is ignored', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '10', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.MaxAttempts', 'Offers per order before admins are alerted', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.OfferTimeoutSeconds', 'Seconds a rider has to accept an offer', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '60', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.SearchRadiusKm', 'Rider search radius around the pickup shop (km)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '10', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Payment.PendingTimeoutMinutes', 'Unpaid card orders are cancelled after (minutes)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Rider.CashInHandLimit', 'Max COD cash a rider may hold before new offers stop', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '5000', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Shop.NearbyRadiusKm', 'Default nearby-shop radius (km)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '7', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Withdrawal.MinAmount', 'Minimum withdrawal amount', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '100', 'decimal');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000001', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Vegetables', 'সবজি', 'vegetables', 1);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000002', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'fruits', NULL, TRUE, FALSE, NULL, NULL, 'Fruits', 'ফল', 'fruits', 2);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000003', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Crops & Grains', 'শস্য ও দানা', 'crops-grains', 3);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000004', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Fish', 'মাছ', 'fish', 4);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000005', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Meat', 'মাংস', 'meat', 5);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000006', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'liquid', NULL, TRUE, FALSE, NULL, NULL, 'Dairy', 'দুগ্ধজাত', 'dairy', 6);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000007', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Eggs & Poultry', 'ডিম ও হাঁস-মুরগি', 'eggs-poultry', 7);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000008', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'livestock', NULL, TRUE, FALSE, NULL, NULL, 'Cattle', 'গবাদি পশু', 'cattle', 8);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000009', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'liquid', NULL, TRUE, FALSE, NULL, NULL, 'Honey & Oil', 'মধু ও তেল', 'honey-oil', 9);
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000010', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Spices', 'মসলা', 'spices', 10);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO catalog."ProductTags" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "Slug")
    VALUES ('00000000-0000-0000-0002-000000000001', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, TRUE, FALSE, NULL, NULL, 'Organic', 'organic');
    INSERT INTO catalog."ProductTags" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "Slug")
    VALUES ('00000000-0000-0000-0002-000000000002', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, TRUE, FALSE, NULL, NULL, 'Fresh Today', 'fresh-today');
    INSERT INTO catalog."ProductTags" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "Slug")
    VALUES ('00000000-0000-0000-0002-000000000003', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, TRUE, FALSE, NULL, NULL, 'Best Seller', 'best-seller');
    INSERT INTO catalog."ProductTags" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "Slug")
    VALUES ('00000000-0000-0000-0002-000000000004', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, TRUE, FALSE, NULL, NULL, 'Seasonal', 'seasonal');
    INSERT INTO catalog."ProductTags" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "Slug")
    VALUES ('00000000-0000-0000-0002-000000000005', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, TRUE, FALSE, NULL, NULL, 'Discount', 'discount');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO finance."Wallets" ("Id", "Balance", "CashInHand", "CreatedBy", "CreatedDateTime", "LastModifiedBy", "LastModifiedDateTime", "OwnerType", "OwnerUserId")
    VALUES ('00000000-0000-0000-0000-00000000f001', 0.0, 0.0, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, NULL, 'platform', NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_BlogPosts_AuthorId" ON content."BlogPosts" ("AuthorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_BlogPosts_Slug" ON content."BlogPosts" ("Slug") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_BlogPosts_Status_PublishedAt" ON content."BlogPosts" ("Status", "PublishedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_CartItems_CustomerId_ProductId" ON sales."CartItems" ("CustomerId", "ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_CartItems_ProductId" ON sales."CartItems" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_CashDeposits_Status_CreatedDateTime" ON finance."CashDeposits" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_CashDeposits_WalletId" ON finance."CashDeposits" ("WalletId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Deliveries_OrderId" ON delivery."Deliveries" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Deliveries_RiderId_Status_AssignedAt" ON delivery."Deliveries" ("RiderId", "Status", "AssignedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_DeliveryChargeRules_RuleType_DeliveryClass_SortOrder" ON config."DeliveryChargeRules" ("RuleType", "DeliveryClass", "SortOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_DeliveryOffers_OrderId" ON delivery."DeliveryOffers" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_DeliveryOffers_RiderId_Status" ON delivery."DeliveryOffers" ("RiderId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_DeliveryOffers_Status_ExpiresAt" ON delivery."DeliveryOffers" ("Status", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "UX_DeliveryOffers_OrderId_Pending" ON delivery."DeliveryOffers" ("OrderId") WHERE "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_FarmerProfiles_UserId" ON shop."FarmerProfiles" ("UserId") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_FarmerProfiles_VerificationStatus" ON shop."FarmerProfiles" ("VerificationStatus");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_FavoriteShops_ShopId" ON shop."FavoriteShops" ("ShopId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_FavoriteShops_UserId_ShopId" ON shop."FavoriteShops" ("UserId", "ShopId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Feedbacks_OrderId" ON content."Feedbacks" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Feedbacks_Status_CreatedDateTime" ON content."Feedbacks" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Feedbacks_UserId" ON content."Feedbacks" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_MarketPrices_CategoryId" ON content."MarketPrices" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_MarketPrices_EffectiveDate_ProductName" ON content."MarketPrices" ("EffectiveDate", "ProductName");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "BRIN_Notifications_CreatedDateTime" ON content."Notifications" USING brin ("CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Notifications_PushPending" ON content."Notifications" ("CreatedDateTime") WHERE "PushedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Notifications_UserId_IsRead_CreatedDateTime" ON content."Notifications" ("UserId", "IsRead", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_OrderItems_OrderId" ON sales."OrderItems" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_OrderItems_ProductId" ON sales."OrderItems" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_OrderItems_ShopOrderId" ON sales."OrderItems" ("ShopOrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Orders_CustomerId_PlacedAt" ON sales."Orders" ("CustomerId", "PlacedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Orders_OrderNo" ON sales."Orders" ("OrderNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Orders_Status_PlacedAt" ON sales."Orders" ("Status", "PlacedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_OrderStatusHistories_OrderId_ChangedAt" ON sales."OrderStatusHistories" ("OrderId", "ChangedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Payments_Method_Status_CreatedDateTime" ON sales."Payments" ("Method", "Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Payments_OrderId" ON sales."Payments" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Payments_ProviderSessionId" ON sales."Payments" ("ProviderSessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_ProductCategories_Slug" ON catalog."ProductCategories" ("Slug") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ProductImages_ProductId_SortOrder" ON catalog."ProductImages" ("ProductId", "SortOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Products_CategoryId_Status_ExpiresAt" ON catalog."Products" ("CategoryId", "Status", "ExpiresAt") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Products_ExpiresAt" ON catalog."Products" ("ExpiresAt") WHERE "Status" = 'active' AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Products_ShopId_Status" ON catalog."Products" ("ShopId", "Status") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Products_TagId" ON catalog."Products" ("TagId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "TRGM_Products_Name" ON catalog."Products" USING gin ("Name" gin_trgm_ops);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_ProductTags_Slug" ON catalog."ProductTags" ("Slug") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_RiderProfiles_CurrentLocation" ON delivery."RiderProfiles" USING gist ("CurrentLocation") WHERE "IsOnShift" = true AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_RiderProfiles_UserId" ON delivery."RiderProfiles" ("UserId") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_RiderProfiles_VerificationStatus" ON delivery."RiderProfiles" ("VerificationStatus");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_RiderShifts_RiderId_StartedAt" ON delivery."RiderShifts" ("RiderId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ShopOrders_OrderId" ON sales."ShopOrders" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ShopOrders_ShopId_Status_CreatedDateTime" ON sales."ShopOrders" ("ShopId", "Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ShopReviews_CustomerId" ON shop."ShopReviews" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ShopReviews_OrderId" ON shop."ShopReviews" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_ShopReviews_ShopId_IsHidden_CreatedDateTime" ON shop."ShopReviews" ("ShopId", "IsHidden", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_ShopReviews_ShopId_OrderId_CustomerId" ON shop."ShopReviews" ("ShopId", "OrderId", "CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Shops_Location" ON shop."Shops" USING gist ("Location");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Shops_OwnerUserId" ON shop."Shops" ("OwnerUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Shops_Slug" ON shop."Shops" ("Slug") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_Shops_Status" ON shop."Shops" ("Status") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "TRGM_Shops_Name" ON shop."Shops" USING gin ("Name" gin_trgm_ops);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_StockMovements_ProductId_OccurredAt" ON catalog."StockMovements" ("ProductId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_StockMovements_ShopId_OccurredAt" ON catalog."StockMovements" ("ShopId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_StockMovements_ShopOrderId" ON catalog."StockMovements" ("ShopOrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "BRIN_UserActionTokens_ExpiresAt" ON identity."UserActionTokens" USING brin ("ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_UserActionTokens_TokenHash" ON identity."UserActionTokens" ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserActionTokens_UserId_Purpose" ON identity."UserActionTokens" ("UserId", "Purpose") WHERE "UsedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserAddresses_UserId_IsDefault" ON identity."UserAddresses" ("UserId", "IsDefault");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserDevices_PushToken" ON identity."UserDevices" ("PushToken");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserDevices_UserId_AppType" ON identity."UserDevices" ("UserId", "AppType") WHERE "RevokedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "BRIN_UserLoginLogs_LoggedInAt" ON identity."UserLoginLogs" USING brin ("LoggedInAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserLoginLogs_UserId_LoggedInAt" ON identity."UserLoginLogs" ("UserId", "LoggedInAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_UserProfiles_Email" ON identity."UserProfiles" ("Email") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_UserProfiles_Status_Roles" ON identity."UserProfiles" ("Status", "Roles");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Wallets_OwnerUserId_OwnerType" ON finance."Wallets" ("OwnerUserId", "OwnerType") NULLS NOT DISTINCT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_WalletTransactions_ReferenceType_ReferenceId" ON finance."WalletTransactions" ("ReferenceType", "ReferenceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_WalletTransactions_WalletId_OccurredAt" ON finance."WalletTransactions" ("WalletId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_WithdrawalRequests_RequestedBy" ON finance."WithdrawalRequests" ("RequestedBy");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_WithdrawalRequests_Status_CreatedDateTime" ON finance."WithdrawalRequests" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE INDEX "IX_WithdrawalRequests_WalletId_Status" ON finance."WithdrawalRequests" ("WalletId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    CREATE UNIQUE INDEX "UX_WithdrawalRequests_WalletId_Open" ON finance."WithdrawalRequests" ("WalletId") WHERE "Status" IN ('pending', 'approved');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122174040_InitialCreate') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122174040_InitialCreate', '10.0.13');
    END IF;
END $EF$;
COMMIT;


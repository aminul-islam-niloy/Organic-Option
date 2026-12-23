START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE sales."OrderItems" ADD "SaleId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE sales."OrderItems" ADD "SalePrice" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE sales."OrderItems" ADD "SaleQuantity" numeric(12,3) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE TABLE catalog."SaleCampaigns" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Title" character varying(120) NOT NULL,
        "TitleBn" character varying(120),
        "Note" character varying(500),
        "NoteBn" character varying(500),
        "MinDiscountPercent" numeric(5,2) NOT NULL,
        "JoinUntil" timestamp with time zone NOT NULL,
        "StartsAt" timestamp with time zone NOT NULL,
        "EndsAt" timestamp with time zone NOT NULL,
        "IsActive" boolean NOT NULL,
        "AnnouncedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_SaleCampaigns" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SaleCampaigns_MinDiscountPercent" CHECK ("MinDiscountPercent" BETWEEN 5 AND 90),
        CONSTRAINT "CK_SaleCampaigns_Period" CHECK ("EndsAt" > "StartsAt" AND "JoinUntil" <= "EndsAt")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE TABLE catalog."ProductSales" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ProductId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "CampaignId" uuid,
        "SalePrice" numeric(18,2) NOT NULL,
        "QuantityLimit" numeric(12,3),
        "PerCustomerLimit" numeric(12,3),
        "StartsAt" timestamp with time zone NOT NULL,
        "EndsAt" timestamp with time zone NOT NULL,
        "IsActive" boolean NOT NULL,
        "StartAnnouncedAt" timestamp with time zone,
        "EndAnnouncedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ProductSales" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ProductSales_Limits" CHECK (("QuantityLimit" IS NULL OR "QuantityLimit" > 0) AND ("PerCustomerLimit" IS NULL OR "PerCustomerLimit" > 0)),
        CONSTRAINT "CK_ProductSales_Period" CHECK ("EndsAt" > "StartsAt"),
        CONSTRAINT "CK_ProductSales_SalePrice" CHECK ("SalePrice" > 0),
        CONSTRAINT "FK_ProductSales_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ProductSales_SaleCampaigns_CampaignId" FOREIGN KEY ("CampaignId") REFERENCES catalog."SaleCampaigns" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ProductSales_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_OrderItems_SaleId" ON sales."OrderItems" ("SaleId") WHERE "SaleId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_ProductSales_CampaignId" ON catalog."ProductSales" ("CampaignId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_ProductSales_EndsAt" ON catalog."ProductSales" ("EndsAt") WHERE "IsActive" AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_ProductSales_ProductId_EndsAt" ON catalog."ProductSales" ("ProductId", "EndsAt") WHERE "IsActive" AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_ProductSales_ShopId_EndsAt" ON catalog."ProductSales" ("ShopId", "EndsAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    CREATE INDEX "IX_SaleCampaigns_EndsAt" ON catalog."SaleCampaigns" ("EndsAt") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    ALTER TABLE sales."OrderItems" ADD CONSTRAINT "FK_OrderItems_ProductSales_SaleId" FOREIGN KEY ("SaleId") REFERENCES catalog."ProductSales" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223193511_ProductSales') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223193511_ProductSales', '10.0.13');
    END IF;
END $EF$;
COMMIT;


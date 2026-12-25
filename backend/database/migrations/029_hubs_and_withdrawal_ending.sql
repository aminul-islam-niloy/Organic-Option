START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE finance."WithdrawalRequests" ALTER COLUMN "AccountNumber" TYPE character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE finance."WithdrawalRequests" ADD "AccountNumberEnding" character varying(4) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    UPDATE finance."WithdrawalRequests" SET "AccountNumberEnding" = right("AccountNumber", 4) WHERE "AccountNumber" NOT LIKE 'enc:v1:%'
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE shop."Shops" ADD "HubId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE sales."ShopOrders" ADD "AtHubAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE sales."ShopOrders" ADD "HubId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    CREATE TABLE shop."Hubs" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Name" character varying(120) NOT NULL,
        "NameBn" character varying(120) NOT NULL,
        "ContactPhone" character varying(30) NOT NULL,
        "Location" geography (point, 4326) NOT NULL,
        "OpensAt" time without time zone NOT NULL,
        "ClosesAt" time without time zone NOT NULL,
        "Note" character varying(500),
        "IsActive" boolean NOT NULL,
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
        CONSTRAINT "PK_Hubs" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Hubs_Times" CHECK ("ClosesAt" > "OpensAt")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.BatchDropOffKm', 'Another order fits on the same way when its address is at most this many km from an address already taken', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '2', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.BatchMaxOrders', 'Orders a rider may carry at the same time when they fit on one way (1 = off)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '3', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    CREATE INDEX "IX_Shops_HubId" ON shop."Shops" ("HubId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    CREATE INDEX "IX_ShopOrders_HubId" ON sales."ShopOrders" ("HubId") WHERE "HubId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    CREATE UNIQUE INDEX "IX_Hubs_Name" ON shop."Hubs" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE sales."ShopOrders" ADD CONSTRAINT "FK_ShopOrders_Hubs_HubId" FOREIGN KEY ("HubId") REFERENCES shop."Hubs" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    ALTER TABLE shop."Shops" ADD CONSTRAINT "FK_Shops_Hubs_HubId" FOREIGN KEY ("HubId") REFERENCES shop."Hubs" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224210218_HubsAndWithdrawalEnding') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261224210218_HubsAndWithdrawalEnding', '10.0.13');
    END IF;
END $EF$;
COMMIT;


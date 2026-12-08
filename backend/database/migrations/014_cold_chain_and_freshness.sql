START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."ShopOrders" ADD "HandOverBy" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."ShopOrders" ADD "HandOverReminderAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE delivery."RiderShifts" ADD "HasColdBox" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE delivery."RiderProfiles" ADD "HasColdBox" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."Orders" ADD "LoadKg" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."Orders" ADD "NeedsColdBox" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."Orders" ADD "RequiredBag" character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.ColdBoxMinDistanceKm', 'Cold goods travelling further than this (km, shop to customer) need a rider with a cold box', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '5', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.ColdBoxSparePenaltyKm', 'Cold-box riders count this many km further away for orders without cold goods (keeps them free)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '1.5', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Shop.FreshHandOverMinutes', 'Minutes after accepting an order with fresh / cold goods by which the shop hands it over', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '45', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    CREATE INDEX "IX_ShopOrders_HandOverBy_Open" ON sales."ShopOrders" ("HandOverBy") WHERE "HandOverBy" IS NOT NULL AND "HandOverReminderAt" IS NULL AND "ReleasedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_RequiredBag" CHECK ("RequiredBag" IN ('medium', 'large', 'container'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    CREATE UNIQUE INDEX "UX_DeliveryOffers_RiderId_Pending" ON delivery."DeliveryOffers" ("RiderId") WHERE "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171857_ColdChainAndFreshness') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261208171857_ColdChainAndFreshness', '10.0.13');
    END IF;
END $EF$;
COMMIT;


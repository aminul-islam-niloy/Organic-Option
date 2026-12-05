START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    ALTER TABLE sales."ShopOrders" ADD "AcceptedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    UPDATE sales."ShopOrders" SET "Status" = 'preparing', "AcceptedAt" = "CreatedDateTime" WHERE "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.BagLargeMaxKg', 'Heaviest order (kg) a large bag carries; heavier needs a container', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.BagMediumMaxKg', 'Heaviest order (kg) a medium bag carries', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '8', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.LoadKgPerDozen', 'Weight assumed per dozen when estimating an order''s load (kg)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0.75', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.LoadKgPerPiece', 'Weight assumed per piece when estimating an order''s load (kg)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0.5', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Shop.AcceptTimeoutMinutes', 'Minutes a shop has to accept a new order before it is cancelled', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '10', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205191546_ShopAcceptanceAndBags') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205191546_ShopAcceptanceAndBags', '10.0.13');
    END IF;
END $EF$;
COMMIT;


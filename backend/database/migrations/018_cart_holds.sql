START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE catalog."StockMovements" DROP CONSTRAINT "CK_StockMovements_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    DROP INDEX sales."IX_CartItems_ProductId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE sales."Orders" ADD "ClientRequestId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE sales."CartItems" ADD "HeldSince" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE sales."CartItems" ADD "HeldUntil" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE sales."CartItems" ADD "PriceWhenAdded" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Cart.CheckoutHoldMinutes', 'Minutes the whole cart is kept from the moment the customer opens the checkout', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '10', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Cart.HoldMinutes', 'Minutes a product is kept for the customer after adding it to the cart (0 = only at checkout)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '15', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Cart.KeepDays', 'Cart lines nobody touched for this many days are removed', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE catalog."StockMovements" ADD CONSTRAINT "CK_StockMovements_Type" CHECK ("Type" IN ('restock', 'sale', 'sale_cancelled', 'adjustment', 'expired', 'returned'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    CREATE UNIQUE INDEX "IX_Orders_CustomerId_ClientRequestId" ON sales."Orders" ("CustomerId", "ClientRequestId") WHERE "ClientRequestId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    CREATE INDEX "IX_CartItems_ProductId_HeldUntil" ON sales."CartItems" ("ProductId", "HeldUntil") INCLUDE ("CustomerId", "Quantity");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    ALTER TABLE sales."CartItems" ADD CONSTRAINT "CK_CartItems_Hold" CHECK (("HeldSince" IS NULL) = ("HeldUntil" IS NULL));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223154409_CartHolds') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223154409_CartHolds', '10.0.13');
    END IF;
END $EF$;
COMMIT;


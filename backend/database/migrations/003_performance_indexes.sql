START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "IX_Products_CreatedDateTime_Id" ON catalog."Products" ("CreatedDateTime" DESC, "Id") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "IX_Orders_DeliveredAt_Delivered" ON sales."Orders" ("DeliveredAt") WHERE "Status" = 'delivered' AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "IX_Orders_PlacedAt_Id" ON sales."Orders" ("PlacedAt" DESC, "Id") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "TRGM_Orders_OrderNo" ON sales."Orders" USING gin ("OrderNo" gin_trgm_ops);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "TRGM_Orders_RecipientName" ON sales."Orders" USING gin ("RecipientName" gin_trgm_ops);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    CREATE INDEX "TRGM_Orders_RecipientPhone" ON sales."Orders" USING gin ("RecipientPhone" gin_trgm_ops);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203214311_PerformanceIndexes') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203214311_PerformanceIndexes', '10.0.13');
    END IF;
END $EF$;
COMMIT;


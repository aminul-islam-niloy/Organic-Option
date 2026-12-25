START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223212600_DeliveryFurtherItems') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.FurtherItemDiscountPercent', 'Reduction (%) of the extra delivery charge for each further product of the same shop; 100 = free', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '100', 'decimal');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223212600_DeliveryFurtherItems') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223212600_DeliveryFurtherItems', '10.0.13');
    END IF;
END $EF$;
COMMIT;


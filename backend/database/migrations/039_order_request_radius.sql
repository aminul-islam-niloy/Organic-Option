START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226193525_OrderRequestRadius') THEN
    ALTER TABLE sales."OrderRequests" ADD "RadiusKm" double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226193525_OrderRequestRadius') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226193525_OrderRequestRadius', '10.0.13');
    END IF;
END $EF$;
COMMIT;


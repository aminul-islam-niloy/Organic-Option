START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203220636_EncryptPersonalData') THEN
    ALTER TABLE delivery."RiderProfiles" ALTER COLUMN "NationalId" TYPE character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203220636_EncryptPersonalData') THEN
    ALTER TABLE delivery."RiderProfiles" ALTER COLUMN "DrivingLicenseNo" TYPE character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203220636_EncryptPersonalData') THEN
    ALTER TABLE shop."FarmerProfiles" ALTER COLUMN "NationalId" TYPE character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261203220636_EncryptPersonalData') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203220636_EncryptPersonalData', '10.0.13');
    END IF;
END $EF$;
COMMIT;


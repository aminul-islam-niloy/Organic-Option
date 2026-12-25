START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225021800_WeeklyPayout') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Withdrawal.FarmerEveryDays', 'A farmer can ask for a payout once in this many days (0 = as often as wanted)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '7', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225021800_WeeklyPayout') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261225021800_WeeklyPayout', '10.0.13');
    END IF;
END $EF$;
COMMIT;


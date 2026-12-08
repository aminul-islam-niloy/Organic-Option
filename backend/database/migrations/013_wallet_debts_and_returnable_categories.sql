START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171123_WalletDebtsAndReturnableCategories') THEN
    ALTER TABLE finance."Wallets" DROP CONSTRAINT "CK_Wallets_Balance";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171123_WalletDebtsAndReturnableCategories') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = TRUE
    WHERE "Id" = '00000000-0000-0000-0001-000000000003';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171123_WalletDebtsAndReturnableCategories') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = TRUE
    WHERE "Id" = '00000000-0000-0000-0001-000000000009';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171123_WalletDebtsAndReturnableCategories') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = TRUE
    WHERE "Id" = '00000000-0000-0000-0001-000000000010';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208171123_WalletDebtsAndReturnableCategories') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261208171123_WalletDebtsAndReturnableCategories', '10.0.13');
    END IF;
END $EF$;
COMMIT;


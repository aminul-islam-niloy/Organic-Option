START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261204134135_CakesCategory') THEN
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000012', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Cakes', 'কেক', 'cakes', 12);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261204134135_CakesCategory') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204134135_CakesCategory', '10.0.13');
    END IF;
END $EF$;
COMMIT;


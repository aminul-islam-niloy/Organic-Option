START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261204133713_DatesDessertsCategory') THEN
    INSERT INTO catalog."ProductCategories" ("Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder")
    VALUES ('00000000-0000-0000-0001-000000000011', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, 'standard', NULL, TRUE, FALSE, NULL, NULL, 'Dates & Desserts', 'খেজুর ও মিষ্টি', 'dates-desserts', 11);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261204133713_DatesDessertsCategory') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204133713_DatesDessertsCategory', '10.0.13');
    END IF;
END $EF$;
COMMIT;


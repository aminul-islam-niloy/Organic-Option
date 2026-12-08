START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    CREATE TABLE catalog."ProductPriceHistories" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ProductId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "CategoryId" uuid NOT NULL,
        "Unit" character varying(40) NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "DiscountPercent" numeric(5,2) NOT NULL,
        "EffectivePrice" numeric(18,2) NOT NULL,
        "ChangedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_ProductPriceHistories" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ProductPriceHistories_Unit" CHECK ("Unit" IN ('item', 'kg', 'gram', 'liter', 'dozen')),
        CONSTRAINT "FK_ProductPriceHistories_ProductCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES catalog."ProductCategories" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ProductPriceHistories_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ProductPriceHistories_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    CREATE INDEX "IX_ProductPriceHistories_CategoryId_Unit_ChangedAt" ON catalog."ProductPriceHistories" ("CategoryId", "Unit", "ChangedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    CREATE INDEX "IX_ProductPriceHistories_ProductId_ChangedAt" ON catalog."ProductPriceHistories" ("ProductId", "ChangedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    CREATE INDEX "IX_ProductPriceHistories_ShopId" ON catalog."ProductPriceHistories" ("ShopId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    INSERT INTO catalog."ProductPriceHistories"
        ("Id", "ProductId", "ShopId", "CategoryId", "Unit", "UnitPrice", "DiscountPercent", "EffectivePrice", "ChangedAt")
    SELECT gen_random_uuid(), p."Id", p."ShopId", p."CategoryId", p."Unit", p."UnitPrice", p."DiscountPercent",
           round(p."UnitPrice" * (1 - p."DiscountPercent" / 100), 2), COALESCE(p."LastModifiedDateTime", p."CreatedDateTime")
    FROM catalog."Products" p
    WHERE p."IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261208180836_ProductPriceHistory') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261208180836_ProductPriceHistory', '10.0.13');
    END IF;
END $EF$;
COMMIT;


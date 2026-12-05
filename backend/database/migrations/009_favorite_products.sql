START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205200348_FavoriteProducts') THEN
    CREATE TABLE shop."FavoriteProducts" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_FavoriteProducts" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FavoriteProducts_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_FavoriteProducts_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205200348_FavoriteProducts') THEN
    CREATE INDEX "IX_FavoriteProducts_ProductId" ON shop."FavoriteProducts" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205200348_FavoriteProducts') THEN
    CREATE UNIQUE INDEX "IX_FavoriteProducts_UserId_ProductId" ON shop."FavoriteProducts" ("UserId", "ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205200348_FavoriteProducts') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205200348_FavoriteProducts', '10.0.13');
    END IF;
END $EF$;
COMMIT;


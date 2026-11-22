START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122180822_GeoHelperFunctions') THEN
    CREATE OR REPLACE FUNCTION public.geo_lat(p geography) RETURNS double precision LANGUAGE sql IMMUTABLE PARALLEL SAFE AS 'SELECT ST_Y(p::geometry)';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122180822_GeoHelperFunctions') THEN
    CREATE OR REPLACE FUNCTION public.geo_lon(p geography) RETURNS double precision LANGUAGE sql IMMUTABLE PARALLEL SAFE AS 'SELECT ST_X(p::geometry)';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261122180822_GeoHelperFunctions') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122180822_GeoHelperFunctions', '10.0.13');
    END IF;
END $EF$;
COMMIT;


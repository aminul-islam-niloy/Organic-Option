-- Runs once on the first start of the postgres container.
-- Separate database for Keycloak; the application database gets PostGIS and pg_trgm (EF migrations also ensure them).
CREATE DATABASE "OrganicOption_Keycloak" OWNER organic_system;

\connect "OrganicOption_Dev"
CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS pg_trgm;

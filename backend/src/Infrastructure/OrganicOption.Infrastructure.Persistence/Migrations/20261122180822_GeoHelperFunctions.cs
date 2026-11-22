using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GeoHelperFunctions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // geography has no ST_X/ST_Y: helpers used by GeoSql.Latitude / GeoSql.Longitude in EF queries.
            migrationBuilder.Sql("CREATE OR REPLACE FUNCTION public.geo_lat(p geography) RETURNS double precision LANGUAGE sql IMMUTABLE PARALLEL SAFE AS 'SELECT ST_Y(p::geometry)';");
            migrationBuilder.Sql("CREATE OR REPLACE FUNCTION public.geo_lon(p geography) RETURNS double precision LANGUAGE sql IMMUTABLE PARALLEL SAFE AS 'SELECT ST_X(p::geometry)';");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.geo_lat(geography);");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.geo_lon(geography);");


        }
    }
}

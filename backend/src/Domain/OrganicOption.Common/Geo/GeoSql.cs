using NetTopologySuite.Geometries;

namespace OrganicOption.Common.Geo;

/// <summary>
/// Latitude / longitude of a <c>geography</c> point inside EF queries. <c>Point.X/Y</c> would translate to
/// <c>ST_X/ST_Y(geography)</c>, which PostGIS does not define; these map to the SQL helpers <c>public.geo_lat</c> /
/// <c>public.geo_lon</c> (<c>ST_Y/ST_X(point::geometry)</c>) created by migration <c>GeoHelperFunctions</c>.
/// Use only inside LINQ-to-Entities queries; in memory use <c>point.Latitude()</c> / <c>point.Longitude()</c>.
/// </summary>
public static class GeoSql
{
    public static double Latitude(Point point) => throw new NotSupportedException("GeoSql.Latitude is only for EF queries.");

    public static double Longitude(Point point) => throw new NotSupportedException("GeoSql.Longitude is only for EF queries.");
}

using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace OrganicOption.Domain.Common;

/// <summary>
/// Creates PostGIS-compatible points. Locations are stored as <c>geography(Point, 4326)</c>:
/// X = longitude, Y = latitude. Distances computed by PostGIS on geography are in metres.
/// </summary>
public static class GeoPoints
{
    public const int Srid = 4326;

    private static readonly GeometryFactory Factory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: Srid);

    public static Point Create(double latitude, double longitude) =>
        Factory.CreatePoint(new Coordinate(longitude, latitude));

    /// <summary>Several places as one value: a distance to it is the distance to the nearest of them.</summary>
    public static MultiPoint CreateMany(IEnumerable<Point> points) => Factory.CreateMultiPoint(points.ToArray());

    public static Point? CreateOrNull(double? latitude, double? longitude) =>
        latitude.HasValue && longitude.HasValue ? Create(latitude.Value, longitude.Value) : null;

    public static double Latitude(this Point point) => point.Y;

    public static double Longitude(this Point point) => point.X;
}

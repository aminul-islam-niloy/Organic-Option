namespace OrganicOption.Common.Geo;

public readonly record struct GeoPoint(double Latitude, double Longitude);

public readonly record struct BoundingBox(double MinLatitude, double MaxLatitude, double MinLongitude, double MaxLongitude);

public static class GeoDistance
{
    private const double EarthRadiusKm = 6371.0;

    /// <summary>Great-circle distance in km (haversine, same formula as the legacy app).</summary>
    public static double Kilometers(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    public static double Kilometers(GeoPoint a, GeoPoint b) => Kilometers(a.Latitude, a.Longitude, b.Latitude, b.Longitude);

    /// <summary>Box that contains every point within <paramref name="radiusKm"/>; used as a SQL prefilter.</summary>
    public static BoundingBox BoxAround(double latitude, double longitude, double radiusKm)
    {
        var latDelta = radiusKm / 111.32;
        var cos = Math.Cos(ToRadians(latitude));
        var lonDelta = cos < 1e-6 ? 180 : radiusKm / (111.32 * cos);
        return new BoundingBox(latitude - latDelta, latitude + latDelta, longitude - lonDelta, longitude + lonDelta);
    }

    /// <summary>ETA in minutes: distance / speed + handling time (legacy: 30 km/h + 7 min).</summary>
    public static int EstimateMinutes(double distanceKm, double averageSpeedKmh, int handlingMinutes) =>
        (int)Math.Ceiling(distanceKm / Math.Max(averageSpeedKmh, 1) * 60 + handlingMinutes);

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}

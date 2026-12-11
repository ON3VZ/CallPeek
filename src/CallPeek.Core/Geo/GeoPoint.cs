namespace CallPeek.Core.Geo;

public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    public bool IsValid =>
        Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180 &&
        !(Latitude == 0 && Longitude == 0);
}

public readonly record struct PathInfo(double DistanceKm, double BearingShortPath, double BearingLongPath, double DistanceLongPathKm);

public static class GreatCircle
{
    private const double EarthRadiusKm = 6371.0088;
    private const double EarthCircumferenceKm = 2 * Math.PI * EarthRadiusKm;

    public static PathInfo Compute(GeoPoint from, GeoPoint to)
    {
        var lat1 = ToRad(from.Latitude);
        var lat2 = ToRad(to.Latitude);
        var dLat = lat2 - lat1;
        var dLon = ToRad(to.Longitude - from.Longitude);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        var distance = EarthRadiusKm * c;

        var y = Math.Sin(dLon) * Math.Cos(lat2);
        var x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon);
        var bearing = Normalize(ToDeg(Math.Atan2(y, x)));

        return new PathInfo(distance, bearing, Normalize(bearing + 180), EarthCircumferenceKm - distance);
    }

    private static double Normalize(double deg) => (deg % 360 + 360) % 360;
    private static double ToRad(double deg) => deg * Math.PI / 180;
    private static double ToDeg(double rad) => rad * 180 / Math.PI;
}

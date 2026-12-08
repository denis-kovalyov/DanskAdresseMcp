namespace DanskAdresseMcp.Common;

/// <summary>Small geodesy helpers shared by the services.</summary>
internal static class Geo
{
    private const double EarthRadiusMeters = 6_371_008.8; // IUGG mean Earth radius

    // Generous box around Denmark, including Bornholm and Christiansø.
    private const double MinLatitude = 54.4, MaxLatitude = 57.9;
    private const double MinLongitude = 7.9, MaxLongitude = 15.3;

    // The rounded range shown to the model in tool descriptions and messages; it lies inside the box above.
    public const double DisplayMinLatitude = 54.5, DisplayMaxLatitude = 57.8;
    public const double DisplayMinLongitude = 8, DisplayMaxLongitude = 15.2;

    /// <summary>Great-circle (straight-line) distance in meters between two WGS84 points.</summary>
    public static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>True for a finite latitude in [-90, 90] and longitude in [-180, 180].</summary>
    public static bool IsValidCoordinate(double lat, double lon) =>
        double.IsFinite(lat) && double.IsFinite(lon) && lat is >= -90 and <= 90 && lon is >= -180 and <= 180;

    public static bool IsInDenmark(double lat, double lon) =>
        lat is >= MinLatitude and <= MaxLatitude && lon is >= MinLongitude and <= MaxLongitude;

    private static double Rad(double deg) => deg * Math.PI / 180.0;
}

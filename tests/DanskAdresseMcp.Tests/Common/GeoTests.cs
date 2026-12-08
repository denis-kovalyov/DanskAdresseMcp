using DanskAdresseMcp.Common;

namespace DanskAdresseMcp.Tests.Common;

public class GeoTests
{
    [Theory]
    // Copenhagen City Hall → Aarhus City Hall (fixture coordinates); expected value from a separate Python haversine.
    [InlineData(55.6756275, 12.56957768, 56.15263055, 10.20320628, 156_705.46)]
    // One degree of longitude on the equator is 2πR / 360.
    [InlineData(0, 0, 0, 1, 2 * Math.PI * 6_371_008.8 / 360)]
    [InlineData(55.6756275, 12.56957768, 55.6756275, 12.56957768, 0)]
    public void Haversine_matches_independent_calculation(double lat1, double lon1, double lat2, double lon2, double expected)
    {
        Assert.Equal(expected, Geo.Haversine(lat1, lon1, lat2, lon2), tolerance: 0.01);
        Assert.Equal(expected, Geo.Haversine(lat2, lon2, lat1, lon1), tolerance: 0.01);
    }

    [Theory]
    [InlineData(55.6761, 12.5683, true)]   // Copenhagen
    [InlineData(55.32, 15.19, true)]       // Christiansø
    [InlineData(54.4, 7.9, true)]          // south-west corner
    [InlineData(57.9, 15.3, true)]         // north-east corner
    [InlineData(54.39, 10, false)]
    [InlineData(57.91, 10, false)]
    [InlineData(56, 7.89, false)]
    [InlineData(56, 15.31, false)]
    [InlineData(59.3293, 18.0686, false)]  // Stockholm
    [InlineData(12.5683, 55.6761, false)]  // Copenhagen with latitude and longitude swapped
    public void IsInDenmark_uses_the_bounding_box(double lat, double lon, bool expected) =>
        Assert.Equal(expected, Geo.IsInDenmark(lat, lon));

    [Fact]
    public void The_range_shown_to_the_model_lies_inside_the_bounding_box()
    {
        Assert.True(Geo.IsInDenmark(Geo.DisplayMinLatitude, Geo.DisplayMinLongitude));
        Assert.True(Geo.IsInDenmark(Geo.DisplayMaxLatitude, Geo.DisplayMaxLongitude));
    }

    [Theory]
    [InlineData(double.NaN, 10)]
    [InlineData(56, double.NaN)]
    [InlineData(double.PositiveInfinity, 10)]
    [InlineData(56, double.NegativeInfinity)]
    [InlineData(90.0001, 10)]
    [InlineData(-90.0001, 10)]
    [InlineData(56, 180.0001)]
    [InlineData(56, -180.0001)]
    public void IsValidCoordinate_rejects_invalid_values(double lat, double lon) =>
        Assert.False(Geo.IsValidCoordinate(lat, lon));

    [Theory]
    [InlineData(90, 180)]
    [InlineData(-90, -180)]
    [InlineData(55.6761, 12.5683)]
    public void IsValidCoordinate_accepts_the_full_range(double lat, double lon) =>
        Assert.True(Geo.IsValidCoordinate(lat, lon));
}

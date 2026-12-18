using Common.Domain.Helpers;
using FluentAssertions;

namespace Common.Domain.Tests.Helpers;

public class GeoDistanceTests
{
    // A degree of longitude shrinks with the cosine of the latitude.
    [Fact]
    public void OneDegreeOfLongitudeAtFortyFiveDegreesNorth_IsAboutSeventyNineKilometres()
        => GeoDistance.Meters(45.0, -74.0, 45.0, -73.0).Should().BeApproximately(78_626d, 300d);

    // Bogota to Medellin: 1.64213° of latitude (182.6 km) against 1.48184° of longitude at ~5.4°N
    // (164.1 km) is a 245.5 km hypotenuse.
    [Fact]
    public void BogotaToMedellin_IsAboutTwoHundredAndFortyFiveKilometres()
        => GeoDistance.Kilometers(4.60971, -74.08175, 6.25184, -75.56359).Should().BeApproximately(245.5d, 1.5d);

    // A stationary vehicle repeats its fix; one NaN would poison a whole odometer.
    [Fact]
    public void TheSamePointTwice_IsZeroAndNotNaN()
        => GeoDistance.Meters(4.60971, -74.08175, 4.60971, -74.08175).Should().BeApproximately(0d, 1e-6);

    [Fact]
    public void AntipodalPoints_AreHalfTheCircumference()
        => GeoDistance.Meters(0d, 0d, 0d, 180d).Should().BeApproximately(20_015_000d, 50_000d);

    [Fact]
    public void ShortUrbanHops_AreMeasuredInMetres()
        => GeoDistance.Meters(4.60971, -74.08175, 4.61071, -74.08175).Should().BeApproximately(111d, 2d);
}

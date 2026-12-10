// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using TrackHub.TripManagement.Application.Common;

namespace TrackHub.TripManagement.Application.UnitTests;

/// <summary>
/// Cases are anchored to independently-known ground truth, not to the current output.
/// </summary>
[TestFixture]
public class GeoDistanceTests
{
    // A degree of LONGITUDE shrinks with the cosine of the latitude. Dropping the cos(lat) term
    // leaves east-west travel overstated everywhere except the equator.
    [Test]
    public void OneDegreeOfLongitudeAtFortyFiveDegreesNorth_IsAboutSeventyNineKilometres()
        => Assert.That(
            GeoDistance.HaversineMeters(45.0, -74.0, 45.0, -73.0),
            Is.EqualTo(78_626d).Within(300d));

    // Bogota to Medellin. A real-world anchor for the fleet this module was built for, derived
    // independently: 1.64213° of latitude (182.6 km) against 1.48184° of longitude at ~5.4°N
    // (164.1 km) is a 245.5 km hypotenuse.
    [Test]
    public void BogotaToMedellin_IsAboutTwoHundredAndFortyFiveKilometres()
        => Assert.That(
            GeoDistance.HaversineMeters(4.60971, -74.08175, 6.25184, -75.56359),
            Is.EqualTo(245_500d).Within(1_500d));

    [Test]
    public void TheSamePointTwice_IsZeroAndNotNaN()
    {
        // A stationary vehicle reports the same fix repeatedly. Math.Sqrt of a whisker-negative
        // rounding artefact would give NaN, and one NaN poisons the odometer for the whole trip.
        var distance = GeoDistance.HaversineMeters(4.60971, -74.08175, 4.60971, -74.08175);

        Assert.Multiple(() =>
        {
            Assert.That(double.IsNaN(distance), Is.False);
            Assert.That(distance, Is.EqualTo(0d).Within(1e-6));
        });
    }

    // Antipodal points are where the haversine's inner term reaches 1, the edge of asin's domain.
    // This asserts the ANSWER (half the circumference, never NaN) for the extreme input; it does not
    // reach the `Math.Min(1d, …)` clamp — antipodal pairs land on 1.0 or just under it, so that
    // clamp remains unreached defensive code rather than tested code.
    [Test]
    public void AntipodalPoints_ClampCleanlyToHalfTheCircumference()
    {
        var distance = GeoDistance.HaversineMeters(0d, 0d, 0d, 180d);

        Assert.Multiple(() =>
        {
            Assert.That(double.IsNaN(distance), Is.False, "the asin domain clamp is missing");
            Assert.That(distance, Is.EqualTo(20_015_000d).Within(50_000d));
        });
    }

    [Test]
    public void ShortUrbanHops_AreMeasuredInMetresNotKilometres()
    {
        // The realistic per-fix leg: a fix every 30 s at city speed is tens of metres. Nothing
        // downstream would flag it if these came back 1000x too large.
        var distance = GeoDistance.HaversineMeters(4.60971, -74.08175, 4.61071, -74.08175);

        Assert.That(distance, Is.EqualTo(111d).Within(2d));
    }
}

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

using NetTopologySuite.Geometries;
using TrackHub.TripManagement.Infrastructure.TripDB.Entities;

namespace Infrastructure.UnitTests;

[TestFixture]
public class TripHeadingTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_fix_far_from_the_previous_one_sets_the_heading()
    {
        var trip = new Trip();
        trip.TryAdvanceProgress(At(4.6, -74.0), Start, 0);
        trip.TryAdvanceProgress(At(4.6, -73.999), Start.AddSeconds(20), 111);

        Assert.That(trip.LastHeading, Is.EqualTo(90).Within(0.1));
    }

    [Test]
    public void A_fix_close_to_the_previous_one_keeps_the_heading()
    {
        var trip = new Trip();
        trip.TryAdvanceProgress(At(4.6, -74.0), Start, 0);
        trip.TryAdvanceProgress(At(4.6, -73.999), Start.AddSeconds(20), 111);
        trip.TryAdvanceProgress(At(4.5999, -73.999), Start.AddSeconds(40), 11);

        Assert.That(trip.LastHeading, Is.EqualTo(90).Within(0.1));
    }

    [Test]
    public void A_fix_long_after_the_previous_one_clears_the_heading()
    {
        var trip = new Trip();
        trip.TryAdvanceProgress(At(4.6, -74.0), Start, 0);
        trip.TryAdvanceProgress(At(4.6, -73.999), Start.AddSeconds(20), 111);
        trip.TryAdvanceProgress(At(4.7, -73.9), Start.AddMinutes(20), 15_700);

        Assert.That(trip.LastHeading, Is.Null);
    }

    [Test]
    public void The_first_fix_has_no_heading()
    {
        var trip = new Trip();
        trip.TryAdvanceProgress(At(4.6, -74.0), Start, 0);

        Assert.That(trip.LastHeading, Is.Null);
    }

    private static Point At(double latitude, double longitude) => new(longitude, latitude) { SRID = 4326 };
}

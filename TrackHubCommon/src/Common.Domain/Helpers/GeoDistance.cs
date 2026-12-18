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

namespace Common.Domain.Helpers;

public static class GeoDistance
{
    private const double EarthRadiusMeters = 6_371_000d;

    // Haversine; the clamp keeps a rounding artefact at antipodal points inside asin's domain.
    public static double Meters(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
    {
        var deltaLatitude = ToRadians(toLatitude - fromLatitude);
        var deltaLongitude = ToRadians(toLongitude - fromLongitude);
        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2)
            + Math.Cos(ToRadians(fromLatitude)) * Math.Cos(ToRadians(toLatitude)) * Math.Pow(Math.Sin(deltaLongitude / 2), 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1d, Math.Sqrt(a)));
    }

    public static double Kilometers(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
        => Meters(fromLatitude, fromLongitude, toLatitude, toLongitude) / Units.MetersPerKilometer;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}

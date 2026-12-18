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

using System.Globalization;
using Common.Domain.Helpers;
using TrackHub.Router.Domain.Helpers;

namespace TrackHub.Router.Infrastructure.Plaspy.Mappers;

internal static class PositionMapper
{
    // Speed is documented in m/s; milleage has no documented unit and is taken as km, emitted in meters.
    private const double MetersPerMileageUnit = Units.MetersPerKilometer;

    public static DateTimeOffset ParseUtc(string value)
        => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    public static string FormatUtc(DateTimeOffset instant)
        => instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    // Location times carry no offset and are in the API user's zone.
    public static DateTimeOffset ParseInZone(string value, TimeZoneInfo zone)
    {
        var parsed = DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return parsed.Kind == DateTimeKind.Unspecified
            ? ZoneTime.FromWallClock(parsed, zone)
            : new DateTimeOffset(parsed.ToUniversalTime());
    }

    public static PositionVm MapToPositionVm(this Location location, DeviceTransporterVm deviceDto, TimeZoneInfo zone)
        => new(
            deviceDto.TransporterId,
            deviceDto.Name,
            deviceDto.TransporterType,
            location.Latitude,
            location.Longitude,
            null,
            ParseInZone(location.DateTime, zone),
            null,
            (location.Speed ?? 0) * Units.KilometersPerHourPerMeterPerSecond,
            location.Course,
            null,
            null,
            null,
            null,
            null,
            new AttributesVm
            {
                Mileage = location.Milleage * MetersPerMileageUnit,
                Temperature = location.Temperature
            });
}

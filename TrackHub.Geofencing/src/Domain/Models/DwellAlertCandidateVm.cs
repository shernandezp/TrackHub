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

namespace TrackHub.Geofencing.Domain.Models;

// Closed visits and the vehicle's timeline (last fix and when it was processed)
/// <summary>
/// Visit whose dwell is not settled yet: open on a geofence with a threshold, or closed.
/// </summary>
public readonly record struct DwellAlertCandidateVm(
    Guid GeofenceEventId,
    Guid AccountId,
    Guid TransporterId,
    Guid GeofenceId,
    string GeofenceName,
    short GeofenceType,
    DateTimeOffset EventDateTime,
    DateTimeOffset? DepartureTimestamp,
    DateTimeOffset? OutsideSinceAt,
    double Latitude,
    double Longitude,
    int? DwellThresholdMinutes,
    DateTimeOffset LastFixAt,
    DateTimeOffset LastFixProcessedAt);

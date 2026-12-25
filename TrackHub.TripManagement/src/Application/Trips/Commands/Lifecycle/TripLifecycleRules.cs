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

namespace TrackHub.TripManagement.Application.Trips.Commands.Lifecycle;

public static class TripLifecycleRules
{
    /// <summary>
    /// A start or an ending happens once, so its key is the trip; a pause or a resume can repeat, so its key carries the instant.
    /// </summary>
    public static string IdempotencyKey(string eventType, Guid tripId, DateTimeOffset now) => eventType switch
    {
        TripEventTypes.TripStarted => $"trip-start:{tripId:N}",
        TripEventTypes.TripCompleted => $"trip-complete:{tripId:N}",
        TripEventTypes.TripCancelled => $"trip-cancel:{tripId:N}",
        TripEventTypes.TripAborted => $"trip-abort:{tripId:N}",
        TripEventTypes.TripPaused => $"trip-pause:{tripId:N}:{now.UtcTicks}",
        TripEventTypes.TripResumed => $"trip-resume:{tripId:N}:{now.UtcTicks}",
        _ => throw new ArgumentOutOfRangeException(nameof(eventType), eventType, "Not a lifecycle event."),
    };

    public static string? AlertSeverityOf(string eventType) => eventType switch
    {
        TripEventTypes.TripStarted or TripEventTypes.TripCompleted => TripAlertSeverities.Info,
        TripEventTypes.TripCancelled => TripAlertSeverities.Warning,
        _ => null,
    };
}

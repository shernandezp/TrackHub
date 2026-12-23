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

using Microsoft.Extensions.Logging;
using TrackHub.Geofencing.Application.GeofenceEvents.Services.Interfaces;

namespace TrackHub.Geofencing.Application.GeofenceEvents.Services;

/// <summary>
/// Dwell-threshold evaluation: emits <c>GeofenceDwellExceeded</c> exactly once per visit whose dwell,
/// measured on the vehicle's own timeline, reached its geofence's threshold. Triggered by elapsed
/// time, not by new positions, so a silent device still alerts. Emission failures leave the
/// visit unstamped and it is retried next cycle (Manager-side dedup makes that safe).
/// </summary>
public class DwellEvaluationService(
    IGeofenceEventReader geofenceEventReader,
    IGeofenceEventWriter geofenceEventWriter,
    IAlertEmitter alertEmitter,
    IBackgroundJobRunRecorder jobRunRecorder,
    ILogger<DwellEvaluationService> logger) : IDwellEvaluationService
{
    public const string JobKey = BackgroundJobKeys.GeofenceDwellEvaluation;

    public async Task<int> EvaluateDwellAsync(CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var candidates = await geofenceEventReader.GetDwellAlertCandidatesAsync(cancellationToken);
        var alerted = 0;

        // Dwell is measured on the vehicle's timeline, and closed visits are settled
        foreach (var candidate in candidates)
        {
            var now = DateTimeOffset.UtcNow;
            var visitEnd = candidate.DepartureTimestamp ?? candidate.OutsideSinceAt ?? VehicleNow(candidate, now);
            var crossedAt = ThresholdCrossedAt(candidate, visitEnd);
            if (crossedAt is null && candidate.DepartureTimestamp is null)
                continue;

            try
            {
                if (crossedAt is { } thresholdCrossedAt)
                {
                    await alertEmitter.EmitGeofenceDwellExceededAsync(new GeofenceAlertDto(
                        candidate.GeofenceEventId,
                        candidate.AccountId,
                        candidate.TransporterId,
                        candidate.GeofenceId,
                        candidate.GeofenceName,
                        candidate.GeofenceType,
                        candidate.EventDateTime,
                        candidate.DepartureTimestamp,
                        (long)(visitEnd - candidate.EventDateTime).TotalSeconds,
                        candidate.Latitude,
                        candidate.Longitude,
                        thresholdCrossedAt), cancellationToken);
                    alerted++;
                }

                // A closed visit that never crossed is stamped too, so a threshold set later cannot alert it.
                await geofenceEventWriter.StampDwellAlertedAsync(candidate.GeofenceEventId, now, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Dwell evaluation failed for event {GeofenceEventId}; it will be retried next cycle", candidate.GeofenceEventId);
            }
        }

        if (alerted > 0)
        {
            try
            {
                await jobRunRecorder.RecordAsync(
                    JobKey,
                    alerted.ToString(),
                    $"geofence-dwell:{startedAt:yyyyMMddHHmmssfff}",
                    "Succeeded",
                    startedAt,
                    DateTimeOffset.UtcNow,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to record background job run for {JobKey}", JobKey);
            }
        }

        return alerted;
    }

    private static DateTimeOffset? ThresholdCrossedAt(DwellAlertCandidateVm candidate, DateTimeOffset visitEnd)
    {
        if (candidate.DwellThresholdMinutes is not { } minutes)
            return null;

        var crossedAt = candidate.EventDateTime.AddMinutes(minutes);
        return crossedAt <= visitEnd ? crossedAt : null;
    }

    // Late or replayed fixes put the vehicle's timeline behind the wall clock; a silent
    // vehicle keeps the lag it had at its last fix, so an on-time one still reaches its threshold.
    private static DateTimeOffset VehicleNow(DwellAlertCandidateVm candidate, DateTimeOffset now)
    {
        var lag = candidate.LastFixProcessedAt - candidate.LastFixAt;
        return lag > TimeSpan.Zero ? now - lag : now;
    }
}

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
using TrackHub.Router.Domain.Interfaces.Geocoding;
using TrackHub.Router.Domain.Interfaces.Geofence;
using TrackHub.Router.Domain.Interfaces.Trip;
using TrackHub.Router.Domain.Models;
using TrackHub.Router.Domain.Helpers;
using TrackHub.Router.Domain.Enumerators;

namespace TrackHub.Router.Application.DevicePositions.Events;

public sealed class PositionsRetrieved
{
    public readonly record struct Notification(
        IEnumerable<PositionVm> Positions,
        AccountSettingsVm Settings,
        OperatorVm Operator,
        DateTimeOffset StartedAt,
        string TriggerType,
        string CorrelationId,
        string? ProviderErrorCode = null,
        string? ProviderErrorMessage = null) : INotification
    {
        public class EventHandler(
            IPositionWriter positionWriter,
            IGeofenceWriter geofenceWriter,
            ITripPositionWriter tripPositionWriter,
            ISyncTelemetryRecorder recorder, // unchanged runs are folded by the worker
            IAlertEventWriter alertWriter,
            IReverseGeocodingService geocodingService,
            IPositionHistorySystemWriter historyWriter,
            ILogger<EventHandler> logger) : INotificationHandler<Notification>
        {
            public async Task Handle(Notification notification, CancellationToken cancellationToken)
            {
                var positions = notification.Positions?.ToArray() ?? [];
                var positionsRead = positions.Length;
                int positionsAccepted = 0;
                string? errorCode = notification.ProviderErrorCode;
                string? errorMessage = notification.ProviderErrorMessage;
                // A provider error is never a silent "0 fixes" success: with nothing read the run FAILED,
                // with some devices read (a partial provider read) it PARTIALLY_SUCCEEDED.
                var providerFailed = notification.ProviderErrorCode is not null;
                var result = providerFailed ? "FAILED" : "SUCCEEDED";

                var validPositionCandidates = positions
                    .Where(PositionValidity.IsStorable)
                    .ToArray();
                var invalidPositionCount = positionsRead - validPositionCandidates.Length;

                // The per-transporter dedupe (freshest fix per transporter wins) applies ONLY to the
                // latest-position projection. The history append below receives every valid fix — a
                // transporter with two active devices records both — while the idempotency key
                // prevents duplicates.
                var validPositions = LatestPerTransporter(validPositionCandidates);
                positionsAccepted = validPositions.Length;
                if (providerFailed || invalidPositionCount > 0)
                {
                    result = validPositions.Length == 0 ? "FAILED" : "PARTIALLY_SUCCEEDED";
                }

                if (invalidPositionCount > 0)
                {
                    var rejected = $"{invalidPositionCount} position(s) rejected by validation.";
                    errorCode ??= "InvalidPosition";
                    errorMessage = errorMessage is null ? rejected : $"{errorMessage} {rejected}";
                }

                try
                {
                    if (validPositions.Length > 0)
                    {
                        // Freshness-critical first: store the latest projection and run geofence
                        // detection with the addresses the provider already supplied. Reverse-
                        // geocoding (with its fleet-wide throttle) is deferred to the enrichment step
                        // below so it can never delay position storage or detection.
                        var writeSucceeded = await positionWriter.AddOrUpdatePositionAsync(validPositions, cancellationToken);
                        if (!writeSucceeded)
                        {
                            result = "FAILED";
                            positionsAccepted = 0;
                            errorCode = "PositionWriteRejected";
                            errorMessage = "Manager rejected the position upsert.";
                        }

                        if (writeSucceeded && notification.Settings.GeofencingEnabled)
                        {
                            // Best-effort, isolated from the sync-run classification: a Geofencing
                            // outage must not flip an already-stored position batch to FAILED nor
                            // raise a false position-sync-failed alert.
                            try
                            {
                                await geofenceWriter.ProcessPositionsAsync(validPositions, notification.Settings.AccountId, cancellationToken);
                            }
                            catch (Exception ex)
                            {
                                logger.LogWarning(ex, "Geofence processing failed for operator {OperatorId} (account {AccountId}); positions were stored.",
                                    notification.Operator.OperatorId, notification.Settings.AccountId);
                            }
                        }

                        if (writeSucceeded && notification.Settings.TripManagementEnabled)
                        {
                            // Best-effort and isolated, exactly like the geofence feed above: a TripManagement
                            // outage must never flip an already-stored position batch to FAILED.
                            try
                            {
                                await tripPositionWriter.ProcessTripPositionsAsync(validPositions, notification.Settings.AccountId, cancellationToken);
                            }
                            catch (Exception ex)
                            {
                                logger.LogWarning(ex, "Trip position processing failed for operator {OperatorId} (account {AccountId}); positions were stored.",
                                    notification.Operator.OperatorId, notification.Settings.AccountId);
                            }
                        }

                        // Best-effort enrichment off the freshness path: fill blank
                        // addresses, re-upsert ONLY the fixes enrichment actually resolved, and
                        // append the enriched history.
                        if (writeSucceeded)
                        {
                            var (enrichedCandidates, resolved) = await EnrichAddressesAsync(validPositionCandidates, cancellationToken);

                            if (resolved.Length > 0)
                            {
                                try
                                {
                                    await positionWriter.AddOrUpdatePositionAsync(LatestPerTransporter(resolved), cancellationToken);
                                }
                                catch (Exception ex)
                                {
                                    logger.LogWarning(ex, "Address back-fill update failed for operator {OperatorId} (account {AccountId}); the fresh projection is already stored.",
                                        notification.Operator.OperatorId, notification.Settings.AccountId);
                                }
                            }

                            // Stored history receives ALL valid fixes (not the deduped latest set) so
                            // multi-device transporters keep every fix. Failures never fail the run.
                            if (notification.Settings.GpsPositionHistoryEnabled)
                            {
                                try
                                {
                                    await historyWriter.AppendRangeAsync(
                                        notification.Settings.AccountId,
                                        notification.Operator.OperatorId,
                                        enrichedCandidates,
                                        cancellationToken);
                                }
                                catch (Exception ex)
                                {
                                    logger.LogWarning(ex, "Position history append failed for operator {OperatorId} (account {AccountId}).",
                                        notification.Operator.OperatorId, notification.Settings.AccountId);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    result = "FAILED";
                    positionsAccepted = 0;
                    errorCode = ex.GetType().Name;
                    errorMessage = ex.Message;
                    logger.LogError(ex, "Position sync failed for operator {OperatorId} (account {AccountId}).",
                        notification.Operator.OperatorId, notification.Settings.AccountId);
                }

                try
                {
                    var run = new OperatorSyncRunDto(
                        AccountId: notification.Settings.AccountId,
                        OperatorId: notification.Operator.OperatorId,
                        TriggerType: notification.TriggerType,
                        Result: result,
                        StartedAt: notification.StartedAt,
                        CompletedAt: DateTimeOffset.UtcNow,
                        DevicesSeen: 0,
                        DevicesAdded: 0,
                        DevicesUpdated: 0,
                        DevicesRemoved: 0,
                        DevicesIgnored: 0,
                        PositionsRead: positionsRead,
                        PositionsAccepted: positionsAccepted,
                        PositionsRejected: positionsAccepted == 0 ? positionsRead : invalidPositionCount, // An older fix of the same unit is not a rejected one
                        ErrorCode: errorCode,
                        ErrorMessage: errorMessage,
                        CorrelationId: notification.CorrelationId);
                    await recorder.RecordSyncRunAsync(SyncRunKind.Position, run, cancellationToken);

                    if (result != "FAILED")
                    {
                        await recorder.ResolveSyncAlertAsync(SyncRunKind.Position, run, "GpsOperatorPositionSyncFailed", null, cancellationToken); // only the worker raises this alert
                    }
                    else
                    {
                        await alertWriter.RecordAsync(new AlertEventDto(
                            AccountId: notification.Settings.AccountId,
                            EventType: "GpsOperatorPositionSyncFailed",
                            Severity: "Warning",
                            SourceModule: "TrackHub.Router.SyncWorker",
                            ResourceType: "Operator",
                            ResourceId: notification.Operator.OperatorId.ToString(),
                            Status: "Open",
                            PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { errorCode, message = errorMessage ?? "Position sync failed" }),
                            DeduplicationKey: $"position-sync-failed:{notification.Operator.OperatorId}"), cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to record sync telemetry for operator {OperatorId}.",
                        notification.Operator.OperatorId);
                }
            }

            // Freshest fix per transporter wins — the latest-position projection.
            private static PositionVm[] LatestPerTransporter(IEnumerable<PositionVm> candidates)
                => candidates
                    .GroupBy(p => p.TransporterId)
                    .Select(g => g
                        .OrderByDescending(p => p.DeviceDateTime)
                        .ThenByDescending(p => p.ServerDateTime ?? DateTimeOffset.MinValue)
                        .First())
                    .ToArray();

            // Returns the enriched positions plus the subset whose blank address was actually
            // resolved, so the caller re-writes only the rows that changed.
            private async Task<(PositionVm[] Positions, PositionVm[] Resolved)> EnrichAddressesAsync(PositionVm[] positions, CancellationToken cancellationToken)
            {
                var resolvedPositions = new List<PositionVm>();
                try
                {
                    var budget = await geocodingService.GetEnrichmentBudgetAsync(cancellationToken);
                    if (budget <= 0)
                    {
                        return (positions, []);
                    }

                    for (var i = 0; i < positions.Length && budget > 0; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(positions[i].Address))
                        {
                            continue;
                        }

                        budget--;
                        var address = await geocodingService.TryResolveAsync(positions[i].Latitude, positions[i].Longitude, cancellationToken);
                        if (address.HasValue && !string.IsNullOrWhiteSpace(address.Value.Address))
                        {
                            positions[i] = positions[i] with
                            {
                                Address = address.Value.Address,
                                City = address.Value.City,
                                State = address.Value.State,
                                Country = address.Value.Country
                            };
                            resolvedPositions.Add(positions[i]);
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Address enrichment failed; storing positions without addresses.");
                }

                return (positions, [.. resolvedPositions]);
            }
        }
    }
}

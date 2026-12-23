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

using Common.Infrastructure;

namespace TrackHub.Geofencing.Infrastructure.Writers;

public sealed class GeofenceEventWriter(IApplicationDbContext context) : IGeofenceEventWriter
{
    public async Task<GeofenceEventVm?> CreateEntryEventAsync(
        GeofenceEventDto geofenceEvent,
        CancellationToken cancellationToken)
    {
        var geofence = await context.Geofences
            .FirstOrDefaultAsync(g => g.GeofenceId == geofenceEvent.GeofenceId, cancellationToken)
            ?? throw new KeyNotFoundException($"Geofence with ID {geofenceEvent.GeofenceId} not found.");

        // Redelivery guard: identical device timestamps only occur when a batch is processed
        // again. The open-visit cache dedupes still-open visits; this catches the case where
        // the visit already COMPLETED (entry + exit in the redelivered batch) and would
        // otherwise be recorded twice.
        var duplicate = await context.GeofenceEvents.AnyAsync(e =>
            e.TransporterId == geofenceEvent.TransporterId
            && e.GeofenceId == geofenceEvent.GeofenceId
            && e.EventDateTime == geofenceEvent.EventDateTime, cancellationToken);
        if (duplicate)
            return null;

        var evt = new GeofenceEvent(
            geofenceEvent.TransporterId,
            geofenceEvent.GeofenceId,
            geofenceEvent.AccountId,
            geofenceEvent.EventDateTime,
            geofenceEvent.Latitude,
            geofenceEvent.Longitude)
        {
            EntryAlertedAt = geofence.AlertOnEntry ? null : geofenceEvent.EventDateTime,
        };

        await context.GeofenceEvents.AddAsync(evt, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (UniqueViolation.Matches(exception, Configurations.GeofenceEventConfiguration.OpenVisitIndex))
        {
            // A concurrent detection pass opened this visit first.
            context.GeofenceEvents.Entry(evt).State = EntityState.Detached;
            return null;
        }

        return CastVm(evt);
    }

    public async Task SetOutsideSinceAsync(
        Guid geofenceEventId,
        DateTimeOffset? outsideSinceAt,
        CancellationToken cancellationToken)
    {
        var evt = await context.GeofenceEvents.FindAsync([geofenceEventId], cancellationToken)
            ?? throw new KeyNotFoundException($"GeofenceEvent with ID {geofenceEventId} not found.");

        context.GeofenceEvents.Attach(evt);

        evt.OutsideSinceAt = outsideSinceAt;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task AdvanceDetectionCursorsAsync(
        Guid accountId,
        IReadOnlyDictionary<Guid, DateTimeOffset> lastFixByTransporter,
        CancellationToken cancellationToken)
    {
        var transporterIds = lastFixByTransporter.Keys.ToList();
        var cursors = await context.TransporterDetectionCursors
            .AsTracking()
            .Where(c => transporterIds.Contains(c.TransporterId))
            .ToDictionaryAsync(c => c.TransporterId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        foreach (var (transporterId, lastFixAt) in lastFixByTransporter)
        {
            if (!cursors.TryGetValue(transporterId, out var cursor))
            {
                await context.TransporterDetectionCursors.AddAsync(new TransporterDetectionCursor(transporterId, accountId, lastFixAt, now), cancellationToken);
            }
            else if (lastFixAt > cursor.LastFixAt)
            {
                cursor.AccountId = accountId;
                cursor.LastFixAt = lastFixAt;
                cursor.LastFixProcessedAt = now;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }


    public async Task<GeofenceEventVm> UpdateExitEventAsync(
        Guid geofenceEventId,
        DateTimeOffset departureTimestamp,
        CancellationToken cancellationToken)
    {
        var evt = await context.GeofenceEvents.FindAsync([geofenceEventId], cancellationToken)
            ?? throw new KeyNotFoundException($"GeofenceEvent with ID {geofenceEventId} not found.");

        context.GeofenceEvents.Attach(evt);

        evt.DepartureTimestamp = departureTimestamp;
        if (!await context.Geofences.Where(g => g.GeofenceId == evt.GeofenceId).Select(g => g.AlertOnExit).FirstOrDefaultAsync(cancellationToken))
        {
            evt.ExitAlertedAt = departureTimestamp;
        }

        await context.SaveChangesAsync(cancellationToken);

        return CastVm(evt);
    }

    public async Task StampDwellAlertedAsync(
        Guid geofenceEventId,
        DateTimeOffset alertedAt,
        CancellationToken cancellationToken)
    {
        var evt = await context.GeofenceEvents.FindAsync([geofenceEventId], cancellationToken)
            ?? throw new KeyNotFoundException($"GeofenceEvent with ID {geofenceEventId} not found.");

        context.GeofenceEvents.Attach(evt);

        evt.DwellAlertedAt = alertedAt;
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task StampEntryAlertedAsync(Guid geofenceEventId, DateTimeOffset alertedAt, CancellationToken cancellationToken)
        => StampAsync(geofenceEventId, evt => evt.EntryAlertedAt = alertedAt, cancellationToken);

    public Task StampExitAlertedAsync(Guid geofenceEventId, DateTimeOffset alertedAt, CancellationToken cancellationToken)
        => StampAsync(geofenceEventId, evt => evt.ExitAlertedAt = alertedAt, cancellationToken);

    private async Task StampAsync(Guid geofenceEventId, Action<GeofenceEvent> stamp, CancellationToken cancellationToken)
    {
        var evt = await context.GeofenceEvents.FindAsync([geofenceEventId], cancellationToken)
            ?? throw new KeyNotFoundException($"GeofenceEvent with ID {geofenceEventId} not found.");

        context.GeofenceEvents.Attach(evt);
        stamp(evt);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static GeofenceEventVm CastVm(GeofenceEvent evt)
        => new(evt.GeofenceEventId,
            evt.TransporterId,
            evt.GeofenceId,
            evt.EventDateTime,
            evt.DepartureTimestamp,
            evt.Latitude,
            evt.Longitude,
            evt.OutsideSinceAt);
}

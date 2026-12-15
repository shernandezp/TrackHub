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

using System.Text.Json;
using Common.Application.Interfaces;
using Common.Domain.Constants;
using Common.Domain.Enums;
using Common.Domain.Helpers;
using TrackHub.Telemetry.Domain.Helpers;

namespace TrackHub.Telemetry.Infrastructure.TelemetryDB.Readers;

public sealed class TransporterConnectivityReader(IApplicationDbContext context, ICurrentPrincipal principal, IVisibleTransporterReader visibleReader)
    : AccountScopedDataAccess(context, principal), ITransporterConnectivityReader
{
    // Same default the Router's sync loop applies when the feature configuration names no interval.
    private const int DefaultStoringIntervalSeconds = 360;

    public async Task<IReadOnlyCollection<TransporterConnectivityVm>> GetTransporterConnectivityAsync(Guid userId, CancellationToken cancellationToken)
    {
        var accountId = await Context.Users
            .Where(u => u.UserId == userId)
            .Select(u => u.AccountId)
            .FirstOrDefaultAsync(cancellationToken);

        var visibleTransporterIds = (await visibleReader.GetVisibleTransporterIdsAsync(userId, accountId, cancellationToken)).ToArray();
        var accountInterval = await GetPollingIntervalSecondsAsync(accountId, cancellationToken);
        var providerMinimums = accountInterval is null
            ? []
            : await GetProviderMinimumsAsync(visibleTransporterIds, cancellationToken);

        var rows = await (
            from transporter in Context.Transporters
            join type in Context.TransporterTypes on transporter.TransporterTypeId equals type.TransporterTypeId
            join position in Context.TransporterPositions on transporter.TransporterId equals position.TransporterId into positions
            from position in positions.DefaultIfEmpty()
            where visibleTransporterIds.Contains(transporter.TransporterId)
            select new
            {
                transporter.TransporterId,
                LastPositionAt = position == null ? (DateTimeOffset?)null : position.DeviceDateTime,
                Attributes = position == null ? null : position.Attributes,
                type.AccBased,
                type.OnlineMinutes,
                type.IgnitionOnOnlineMinutes
            })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        return [.. rows.Select(r => new TransporterConnectivityVm(
            r.TransporterId,
            r.LastPositionAt,
            r.LastPositionAt is { } lastPositionAt
                ? OnlineWindow.Until(
                    lastPositionAt,
                    r.Attributes?.Ignition == true,
                    r.AccBased,
                    r.OnlineMinutes,
                    r.IgnitionOnOnlineMinutes,
                    OnlineWindow.Floor(accountInterval, providerMinimums.GetValueOrDefault(r.TransporterId)),
                    now)
                : null,
            accountInterval is not null))];
    }

    // A unit with devices on several providers is polled at the pace of its slowest one.
    private async Task<Dictionary<Guid, int>> GetProviderMinimumsAsync(Guid[] transporterIds, CancellationToken cancellationToken)
    {
        var protocols = await (
            from assignment in Context.TransporterDeviceAssignments
            join @operator in Context.Operators on assignment.Device.OperatorId equals @operator.OperatorId
            where assignment.Status == (int)AssignmentStatus.Active && transporterIds.Contains(assignment.TransporterId)
            select new { assignment.TransporterId, @operator.ProtocolType })
            .Distinct()
            .ToListAsync(cancellationToken);

        return protocols
            .GroupBy(p => p.TransporterId)
            .ToDictionary(
                g => g.Key,
                g => g.Max(p => ProviderPolling.MinPositionIntervalSeconds((ProtocolType)p.ProtocolType)));
    }

    // Only gps.integration accounts are polled in the background; the others refresh their last
    // position when someone reads the live map, so no polling cadence applies to them.
    private async Task<int?> GetPollingIntervalSecondsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var feature = await Context.AccountFeatures
            .Where(f => f.AccountId == accountId
                && f.FeatureKey == FeatureKeys.GpsIntegration
                && (f.EffectiveFrom == null || f.EffectiveFrom <= now)
                && (f.EffectiveTo == null || f.EffectiveTo >= now))
            .OrderByDescending(f => f.EffectiveFrom ?? DateTimeOffset.MinValue)
            .ThenByDescending(f => f.AccountFeatureId)
            .FirstOrDefaultAsync(cancellationToken);

        if (feature is null || !feature.Enabled)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(feature.ConfigurationJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(feature.ConfigurationJson);
                if (doc.RootElement.TryGetProperty("storingIntervalSeconds", out var value)
                    && value.TryGetInt32(out var seconds)
                    && seconds > 0)
                {
                    return seconds;
                }
            }
            catch (JsonException)
            {
                return DefaultStoringIntervalSeconds;
            }
        }
        return DefaultStoringIntervalSeconds;
    }
}

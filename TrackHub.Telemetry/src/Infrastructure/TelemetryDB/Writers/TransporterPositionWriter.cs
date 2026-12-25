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

using Common.Application.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace TrackHub.Telemetry.Infrastructure.TelemetryDB.Writers;

public sealed class TransporterPositionWriter(IApplicationDbContext context, ICurrentPrincipal principal)
    : AccountScopedDataAccess(context, principal), ITransporterPositionWriter
{

    public async Task BulkTransporterPositionAsync(IEnumerable<TransporterPositionDto> positionsDto, CancellationToken cancellationToken)
    {
        var incoming = positionsDto.OrderBy(p => p.TransporterId).ToList();
        if (incoming.Count == 0)
        {
            return;
        }

        var transporterIds = incoming.Select(p => p.TransporterId).Distinct().ToArray();

        // The DTO carries no AccountId, so AccountScopeBehavior finds nothing to compare and lets
        // the batch through: without this an account-bound service client could overwrite the live
        // map position of any transporter in any tenant, given only its id.
        if (!CanAccessAllAccounts)
        {
            var owners = await Context.Transporters
                .Where(t => transporterIds.Contains(t.TransporterId))
                .Select(t => new { t.TransporterId, t.AccountId })
                .ToDictionaryAsync(t => t.TransporterId, t => t.AccountId, cancellationToken);

            foreach (var transporterId in transporterIds)
            {
                RequireAccountAccess(owners.TryGetValue(transporterId, out var owner) ? owner : Guid.Empty);
            }
        }

        // The freshness test runs inside the write, so a concurrent batch can never be overwritten
        // with an older fix. ON CONFLICT may touch a row once per statement: the handler sends one
        // position per transporter. A parked unit repeats its last fix without the address resolved for it since.
        await Context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO telemetry.transporter_position AS latest
                (id, transporterid, geometryid, latitude, longitude, altitude, datetime, speed, course,
                 "eventId", address, city, state, country, attributes)
            SELECT uuidv7(), p.*
            FROM unnest(@transporterids, @geometryids, @latitudes, @longitudes, @altitudes, @datetimes, @speeds,
                        @courses, @eventids, @addresses, @cities, @states, @countries, @attributes)
                AS p(transporterid, geometryid, latitude, longitude, altitude, datetime, speed, course,
                     eventid, address, city, state, country, attributes)
            ON CONFLICT (transporterid) DO UPDATE SET
                (address, city, state, country) = (
                    SELECT CASE WHEN known THEN latest.address ELSE excluded.address END,
                           CASE WHEN known THEN latest.city ELSE excluded.city END,
                           CASE WHEN known THEN latest.state ELSE excluded.state END,
                           CASE WHEN known THEN latest.country ELSE excluded.country END
                    FROM (SELECT latest.datetime = excluded.datetime AND latest.latitude = excluded.latitude
                              AND latest.longitude = excluded.longitude AND coalesce(excluded.address, '') = '') AS same_fix(known)),
                geometryid = excluded.geometryid,
                latitude = excluded.latitude,
                longitude = excluded.longitude,
                altitude = excluded.altitude,
                datetime = excluded.datetime,
                speed = excluded.speed,
                course = excluded.course,
                "eventId" = excluded."eventId",
                attributes = excluded.attributes
            WHERE latest.datetime <= excluded.datetime
            """,
            [
                ArrayParameter("transporterids", NpgsqlDbType.Uuid, incoming.Select(p => p.TransporterId)),
                ArrayParameter("geometryids", NpgsqlDbType.Uuid, incoming.Select(p => p.GeometryId)),
                ArrayParameter("latitudes", NpgsqlDbType.Double, incoming.Select(p => p.Latitude)),
                ArrayParameter("longitudes", NpgsqlDbType.Double, incoming.Select(p => p.Longitude)),
                ArrayParameter("altitudes", NpgsqlDbType.Double, incoming.Select(p => p.Altitude)),
                ArrayParameter("datetimes", NpgsqlDbType.TimestampTz, incoming.Select(p => p.DeviceDateTime.ToUniversalTime())),
                ArrayParameter("speeds", NpgsqlDbType.Double, incoming.Select(p => p.Speed)),
                ArrayParameter("courses", NpgsqlDbType.Double, incoming.Select(p => p.Course)),
                ArrayParameter("eventids", NpgsqlDbType.Integer, incoming.Select(p => p.EventId)),
                ArrayParameter("addresses", NpgsqlDbType.Text, incoming.Select(p => p.Address)),
                ArrayParameter("cities", NpgsqlDbType.Text, incoming.Select(p => p.City)),
                ArrayParameter("states", NpgsqlDbType.Text, incoming.Select(p => p.State)),
                ArrayParameter("countries", NpgsqlDbType.Text, incoming.Select(p => p.Country)),
                ArrayParameter("attributes", NpgsqlDbType.Json, incoming.Select(p => MapAttributes(p.Attributes))),
            ],
            cancellationToken);
    }

    private static NpgsqlParameter ArrayParameter<T>(string name, NpgsqlDbType elementType, IEnumerable<T> values)
        => new(name, NpgsqlDbType.Array | elementType) { Value = values.ToArray() };

    private static AttributesVm? MapAttributes(AttributesDto? attributes)
        => attributes == null ? null : new AttributesVm(
            attributes.Value.Ignition,
            attributes.Value.Satellites,
            attributes.Value.Mileage,
            attributes.Value.Hourmeter,
            attributes.Value.Temperature,
            attributes.Value.Extra);

    public async Task DeleteTransporterPositionAsync(Guid transporterId, CancellationToken cancellationToken)
    {
        var position = await Context.TransporterPositions
            .AsTracking()
            .FirstOrDefaultAsync(t => t.TransporterId == transporterId, cancellationToken);

        if (position is not null)
        {
            Context.TransporterPositions.Remove(position);
            await Context.SaveChangesAsync(cancellationToken);
        }
    }
}

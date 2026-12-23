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

using NetTopologySuite;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using Npgsql;
using NpgsqlTypes;

namespace TrackHub.TripManagement.Infrastructure.TripDB.Writers;

public sealed class RoutePlanLegStore(ApplicationDbContext context) : IRoutePlanLegStore
{
    private static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(TripGeometryDefaults.Srid);

    public async Task SaveAsync(
        Guid tripId, Guid routePlanId, Guid accountId, IReadOnlyCollection<RoutePlanLegDto> legs, CancellationToken cancellationToken)
    {
        var writer = new WKBWriter(ByteOrder.LittleEndian, handleSRID: false, emitZ: false, emitM: true);

        await context.Database.ExecuteSqlRawAsync(
            """
            WITH superseded AS (
                DELETE FROM trip.route_plan_legs l
                USING trip.route_plans p
                WHERE p.id = l.routeplanid AND p.tripid = @trip AND p.accountid = @account AND p.id <> @plan)
            INSERT INTO trip.route_plan_legs (routeplanid, legindex, accountid, tripstopid, distancemeters, durationseconds, path)
            SELECT @plan, x.legindex, @account, x.tripstopid, x.distancemeters, x.durationseconds,
                   ST_SetSRID(ST_GeomFromWKB(x.path), 4326)
            FROM unnest(@indexes, @stops, @distances, @durations, @paths)
                 AS x(legindex, tripstopid, distancemeters, durationseconds, path)
            """,
            [
                new NpgsqlParameter("trip", tripId),
                new NpgsqlParameter("account", accountId),
                new NpgsqlParameter("plan", routePlanId),
                new NpgsqlParameter("indexes", NpgsqlDbType.Array | NpgsqlDbType.Integer) { Value = legs.Select(l => l.Index).ToArray() },
                new NpgsqlParameter("stops", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = legs.Select(l => l.TripStopId).ToArray() },
                new NpgsqlParameter("distances", NpgsqlDbType.Array | NpgsqlDbType.Double) { Value = legs.Select(l => l.DistanceMeters).ToArray() },
                new NpgsqlParameter("durations", NpgsqlDbType.Array | NpgsqlDbType.Integer) { Value = legs.Select(l => l.DurationSeconds).ToArray() },
                new NpgsqlParameter("paths", NpgsqlDbType.Array | NpgsqlDbType.Bytea) { Value = legs.Select(l => writer.Write(Line(l.Points))).ToArray() },
            ],
            cancellationToken);
    }

    public async Task<RouteProgressVm?> GetProgressAsync(
        Guid tripId, Guid accountId, Guid tripStopId, double latitude, double longitude, CancellationToken cancellationToken)
    {
        var progress = await context.Database
            .SqlQuery<Progress>($"""
                SELECT greatest(l.durationseconds - ST_InterpolatePoint(l.path, v.point), 0) AS "RemainingSeconds",
                       ST_Distance(ST_Force2D(l.path)::geography, v.point::geography) AS "OffRouteMeters",
                       p.corridormeters AS "CorridorMeters"
                  FROM trip.trips t
                  JOIN trip.route_plans p ON p.id = t.routeplanid AND p.status = {RoutePlanStatuses.Ready}
                  JOIN trip.route_plan_legs l ON l.routeplanid = p.id AND l.tripstopid = {tripStopId}
                 CROSS JOIN (SELECT ST_SetSRID(ST_MakePoint({longitude}, {latitude}), 4326) AS point) v
                 WHERE t.id = {tripId} AND t.accountid = {accountId}
                """)
            .ToListAsync(cancellationToken);

        return progress.Count == 0
            ? null
            : new RouteProgressVm(progress[0].RemainingSeconds, progress[0].OffRouteMeters, progress[0].CorridorMeters);
    }

    private static LineString Line(IReadOnlyCollection<TimedCoordinateVm> points)
    {
        var sequence = Factory.CoordinateSequenceFactory.Create(points.Count, Ordinates.XYM);
        var index = 0;
        foreach (var point in points)
        {
            sequence.SetX(index, point.Longitude);
            sequence.SetY(index, point.Latitude);
            sequence.SetM(index, point.ElapsedSeconds);
            index++;
        }
        return Factory.CreateLineString(sequence);
    }

    private sealed class Progress
    {
        public double RemainingSeconds { get; set; }

        public double OffRouteMeters { get; set; }

        public int CorridorMeters { get; set; }
    }
}

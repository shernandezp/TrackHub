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

using System.Data;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using Npgsql;
using TrackHub.TripManagement.Domain.Exceptions;

namespace TrackHub.TripManagement.Infrastructure.TripDB.Readers;

public sealed class RoadNetworkReader(ApplicationDbContext context) : IRoadNetwork
{
    private const string NoRoadData = "RD001";

    public async Task<IReadOnlyCollection<RoadLegVm>> RouteAsync(
        IReadOnlyCollection<CoordinateVm> waypoints, double? heading, string profile, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var wkb = new WKBReader();
        var legs = new List<RoadLegVm>();

        await ReadAsync(
            "SELECT leg, distancem, durations, ST_AsBinary(geom) FROM road.route(@lats, @lons, @profile, @heading) ORDER BY leg",
            waypoints, profile, timeout,
            row =>
            {
                var line = (LineString)wkb.Read((byte[])row[3]);
                var path = line.CoordinateSequence;
                var points = new TimedCoordinateVm[path.Count];
                for (var i = 0; i < points.Length; i++)
                {
                    points[i] = new TimedCoordinateVm(path.GetY(i), path.GetX(i), path.GetM(i));
                }
                legs.Add(new RoadLegVm(row.GetInt32(0) - 1, row.GetDouble(1), row.GetDouble(2), points));
            },
            cancellationToken,
            new NpgsqlParameter("heading", NpgsqlTypes.NpgsqlDbType.Double) { Value = (object?)heading ?? DBNull.Value });

        return legs;
    }

    public async Task<double[,]> MatrixAsync(
        IReadOnlyCollection<CoordinateVm> waypoints, string profile, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var seconds = new double[waypoints.Count, waypoints.Count];

        await ReadAsync(
            "SELECT fromwaypoint, towaypoint, seconds FROM road.matrix(@lats, @lons, @profile)",
            waypoints, profile, timeout,
            row => seconds[row.GetInt32(0) - 1, row.GetInt32(1) - 1] = row.GetDouble(2),
            cancellationToken);

        return seconds;
    }

    private async Task ReadAsync(
        string sql, IReadOnlyCollection<CoordinateVm> waypoints, string profile, TimeSpan timeout, Action<IDataRecord> read,
        CancellationToken cancellationToken, NpgsqlParameter? extra = null)
    {
        try
        {
            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await using var command = context.Database.GetDbConnection().CreateCommand();
                command.CommandText = sql;
                command.CommandTimeout = Math.Max(1, (int)Math.Ceiling(timeout.TotalSeconds));
                command.Parameters.Add(new NpgsqlParameter("lats", waypoints.Select(w => w.Latitude).ToArray()));
                command.Parameters.Add(new NpgsqlParameter("lons", waypoints.Select(w => w.Longitude).ToArray()));
                command.Parameters.Add(new NpgsqlParameter("profile", profile));
                if (extra is not null)
                {
                    command.Parameters.Add(extra);
                }

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    read(reader);
                }
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
        catch (PostgresException exception)
        {
            throw new RoutingUnavailableException(
                exception.SqlState == NoRoadData ? TripErrorCodes.RoutingNotConfigured : TripErrorCodes.RoutingUnavailable,
                exception.MessageText);
        }
        catch (NpgsqlException exception)
        {
            throw new RoutingUnavailableException(
                TripErrorCodes.RoutingUnavailable,
                exception.InnerException is TimeoutException
                    ? $"The road query took longer than {timeout.TotalSeconds:0} second(s)."
                    : exception.Message);
        }
    }
}

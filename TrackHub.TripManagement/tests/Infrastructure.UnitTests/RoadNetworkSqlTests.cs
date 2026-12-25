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

using Common.Testing;
using Npgsql;

namespace Infrastructure.UnitTests;

// A 4 x 3 grid of 500 m streets at 33° S: nodes are row * 10 + column + 1, horizontal segments 100 + row * 10 + column
// (west to east), vertical segments 200 + row * 10 + column (south to north). Every segment takes 50 s except the ones
// the fixture changes. A leg also takes the seconds of leaving a stop and arriving at the next: 48 for a car, 75 for a truck or bus.
[TestFixture]
public class RoadNetworkSqlTests
{
    private const double South = -33.45;
    private const double Middle = -33.4455;
    private const double North = -33.441;
    private const double West = -70.66;
    private const double Column = 0.005393;
    private const double CarStop = 48;
    private const double HeavyStop = 75;
    private const string OnTheClosedStreet = "ST_DWithin(geom, ST_SetSRID(ST_MakePoint(-70.6519105, -33.4455), 4326), 0.000001)";

    private const string Grid =
        """
        WITH node AS (
            SELECT r * 10 + c + 1 AS id, -70.66 + c * 0.005393 AS x, -33.45 + r * 0.0045 AS y
            FROM generate_series(0, 2) r, generate_series(0, 3) c),
        edge AS (
            SELECT 100 + r * 10 + c AS id, r * 10 + c + 1 AS source, r * 10 + c + 2 AS target
            FROM generate_series(0, 2) r, generate_series(0, 2) c
            UNION ALL
            SELECT 200 + r * 10 + c, r * 10 + c + 1, (r + 1) * 10 + c + 1
            FROM generate_series(0, 1) r, generate_series(0, 3) c),
        degree AS (
            SELECT n, count(*) AS d FROM (SELECT source AS n FROM edge UNION ALL SELECT target FROM edge) x GROUP BY n)
        INSERT INTO road.segment
        SELECT e.id, e.id, e.source, e.target, 'residential', 5, 'Calle ' || e.id,
               ST_Length(ST_MakeLine(ST_MakePoint(a.x, a.y), ST_MakePoint(b.x, b.y))::geography),
               50, 50, 50, 50, 50, 50, false, false, false, false, ds.d >= 3, dt.d >= 3,
               degrees(ST_Azimuth(ST_MakePoint(a.x, a.y), ST_MakePoint(b.x, b.y))),
               degrees(ST_Azimuth(ST_MakePoint(a.x, a.y), ST_MakePoint(b.x, b.y))),
               1, 1, 1, a.x, a.y, b.x, b.y, ST_SetSRID(ST_MakeLine(ST_MakePoint(a.x, a.y), ST_MakePoint(b.x, b.y)), 4326)
        FROM edge e
        JOIN node a ON a.id = e.source JOIN node b ON b.id = e.target
        JOIN degree ds ON ds.n = e.source JOIN degree dt ON dt.n = e.target;

        UPDATE road.segment SET lightfwd = 80, lightrev = 80, heavyfwd = 80, heavyrev = 80, truckfwd = 80, truckrev = 80 WHERE id = 200;
        UPDATE road.segment SET lightrev = -1, heavyrev = -1, truckrev = -1 WHERE id = 110;
        UPDATE road.segment SET nohgv = true WHERE id = 111;
        UPDATE road.segment SET class = 'service', rank = 6 WHERE id = 121;
        UPDATE road.segment SET heavyfwd = 100, heavyrev = 100, truckfwd = 130, truckrev = 130 WHERE id = 122;
        INSERT INTO road.turnrestriction VALUES (1, 100, 201);
        INSERT INTO road.segment
        SELECT 900, 900, 901, 902, 'residential', 5, 'Aislada', 499, 50, 50, 50, 50, 50, 50, false, false, false, false, false, false,
               90, 90, 0, 0, 0, -70.66, -33.40, -70.654607, -33.40,
               ST_SetSRID(ST_MakeLine(ST_MakePoint(-70.66, -33.40), ST_MakePoint(-70.654607, -33.40)), 4326);
        """;

    private ThrowawayDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CreateNetwork()
    {
        _database = await ThrowawayDatabase.CreateAsync("road_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);
        try
        {
            await ExecuteAsync("CREATE EXTENSION IF NOT EXISTS postgis; CREATE EXTENSION IF NOT EXISTS pgrouting;");
        }
        catch (PostgresException exception)
        {
            Assert.Ignore($"The pgRouting extension cannot be created on the test server: {exception.MessageText}");
        }
        await ExecuteAsync(await File.ReadAllTextAsync(TripDatabase.RoadSchemaScript()));
        await ExecuteAsync(Grid);
    }

    [OneTimeTearDown]
    public async Task DropNetwork()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Test]
    public async Task A_stop_in_the_middle_of_a_street_ends_one_leg_and_starts_the_next()
    {
        var legs = await RouteAsync("car", (South, West), (South, West + 2.5 * Column), (North, West + 3 * Column));

        Assert.Multiple(() =>
        {
            Assert.That(legs.Select(l => l.Leg), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(legs[0].DistanceMeters, Is.EqualTo(1250).Within(10));
            Assert.That(legs[1].DistanceMeters, Is.EqualTo(1250).Within(10));
            Assert.That(legs[0].DurationSeconds, Is.EqualTo(125 + CarStop).Within(0.5));
            Assert.That(legs.Select(l => l.FirstMeasure), Is.All.EqualTo(0));
            Assert.That(legs.Select(l => l.LastMeasure - l.DurationSeconds), Is.All.EqualTo(0).Within(1e-6));
            Assert.That(legs.Select(l => l.MeasuresNeverDecrease), Is.All.True);
        });
    }

    [Test]
    public async Task Two_stops_at_the_same_position_give_a_leg_of_zero()
    {
        var legs = await RouteAsync("car", (South, West + 0.5 * Column), (South, West + 0.5 * Column), (North, West + 3 * Column));

        Assert.Multiple(() =>
        {
            Assert.That(legs[0].DistanceMeters, Is.Zero);
            Assert.That(legs[0].DurationSeconds, Is.Zero);
            Assert.That(legs[0].Points, Is.EqualTo(2));
            Assert.That(legs[1].DistanceMeters, Is.GreaterThan(2000));
        });
    }

    [Test]
    public async Task A_forbidden_turn_is_not_taken()
    {
        const string throughTheTurn = "ST_DWithin(geom, ST_SetSRID(ST_MakePoint(-70.654607, -33.45), 4326), 0.000001)";
        (double, double) from = (South, West + 0.02 * Column);
        (double, double) to = (South + 0.98 * 0.0045, West + Column);
        var restricted = await RouteAsync("car", throughTheTurn, from, to);

        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "DELETE FROM road.turnrestriction");
        var free = await RouteAsync(connection, "car", throughTheTurn, from, to);
        await transaction.RollbackAsync();

        Assert.Multiple(() =>
        {
            Assert.That(free[0].Probe, Is.True);
            Assert.That(free[0].DurationSeconds, Is.EqualTo(103.4 + CarStop).Within(0.5));
            Assert.That(restricted[0].Probe, Is.False);
            Assert.That(restricted[0].DurationSeconds, Is.EqualTo(136.2 + CarStop).Within(0.5));
        });
    }

    [Test]
    public async Task A_turn_at_a_junction_costs_seconds_and_going_straight_does_not()
    {
        var leftTurn = await DelayAsync((South, West + 1.5 * Column), (South + 0.0022, West + 2 * Column), forwards: true, 0);
        var rightTurn = await DelayAsync((South + 0.0022, West + 2 * Column), (South, West + 1.5 * Column), forwards: false, 0);
        var straight = await DelayAsync((South, West + 0.5 * Column), (South, West + 2.5 * Column), forwards: true, 1);

        Assert.Multiple(() =>
        {
            Assert.That(leftTurn, Is.InRange(2, 6));
            Assert.That(rightTurn, Is.InRange(2, 6));
            Assert.That(leftTurn, Is.GreaterThan(rightTurn));
            Assert.That(straight, Is.InRange(0, 0.1));
        });
    }

    [Test]
    public async Task A_truck_goes_around_the_street_closed_to_it_and_a_car_drives_through()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "UPDATE road.segment SET truckfwd = 40, truckrev = 40 WHERE id >= 200");
        var car = await RouteAsync(connection, "car", OnTheClosedStreet, (Middle, West + 0.5 * Column), (Middle, West + 2.5 * Column));
        var truck = await RouteAsync(connection, "truck", OnTheClosedStreet, (Middle, West + 0.5 * Column), (Middle, West + 2.5 * Column));
        await transaction.RollbackAsync();

        Assert.Multiple(() =>
        {
            Assert.That(car[0].Probe, Is.True);
            Assert.That(car[0].DistanceMeters, Is.EqualTo(1000).Within(10));
            Assert.That(truck[0].Probe, Is.False);
            Assert.That(truck[0].DistanceMeters, Is.EqualTo(2000).Within(10));
        });
    }

    [Test]
    public async Task A_truck_takes_the_street_closed_to_it_when_the_way_around_is_far_longer_and_its_time_is_the_driving_time()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "UPDATE road.segment SET truckfwd = 1000, truckrev = 1000 WHERE id >= 200");
        var truck = await RouteAsync(connection, "truck", OnTheClosedStreet, (Middle, West + 0.5 * Column), (Middle, West + 2.5 * Column));
        await transaction.RollbackAsync();

        Assert.Multiple(() =>
        {
            Assert.That(truck[0].Probe, Is.True);
            Assert.That(truck[0].DistanceMeters, Is.EqualTo(1000).Within(10));
            Assert.That(truck[0].DurationSeconds, Is.EqualTo(100 + HeavyStop).Within(0.5));
        });
    }

    [Test]
    public async Task Each_vehicle_class_takes_its_own_time()
    {
        var seconds = new Dictionary<string, double>();
        foreach (var profile in new[] { "car", "motorcycle", "truck", "bus" })
        {
            seconds[profile] = (await RouteAsync(profile, (North, West + 1.5 * Column), (North, West + 3 * Column)))[0].DurationSeconds;
        }

        Assert.Multiple(() =>
        {
            Assert.That(seconds["motorcycle"], Is.EqualTo(seconds["car"]));
            Assert.That(seconds["bus"] - seconds["car"], Is.EqualTo(50 + HeavyStop - CarStop).Within(0.01));
            Assert.That(seconds["truck"] - seconds["car"], Is.EqualTo(80 + HeavyStop - CarStop).Within(0.01));
        });
    }

    [Test]
    public async Task A_stop_on_a_street_closed_to_trucks_stays_on_it_for_a_truck()
    {
        Assert.That(await SnapAsync(Middle, West + 1.5 * Column, "truck"), Is.EqualTo(111));
    }

    [Test]
    public async Task A_stop_on_a_service_road_stays_on_it()
    {
        Assert.That(await SnapAsync(North, West + 1.5 * Column, "car"), Is.EqualTo(121));
    }

    [Test]
    public async Task A_stop_past_the_end_of_a_road_is_placed_just_inside_it()
    {
        Assert.That(await FractionAsync((South, West - 0.001)), Is.GreaterThan(0).And.LessThan(1));
    }

    [Test]
    public async Task A_vehicle_heading_against_a_one_way_street_is_placed_on_another_street()
    {
        Assert.Multiple(async () =>
        {
            Assert.That(await SnapAsync(Middle, West + 0.5 * Column, "car", 90), Is.EqualTo(110));
            Assert.That(await SnapAsync(Middle, West + 0.5 * Column, "car", 270), Is.Not.EqualTo(110).And.Not.Null);
        });
    }

    [Test]
    public async Task A_route_from_a_moving_vehicle_has_no_departure_time()
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT (SELECT sum(durations) FROM road.route(@lats, @lons, 'car')) - (SELECT sum(durations) FROM road.route(@lats, @lons, 'car', 90))", connection);
        command.Parameters.AddWithValue("lats", new[] { South, South });
        command.Parameters.AddWithValue("lons", new[] { West + 0.5 * Column, West + 2.5 * Column });

        Assert.That((double)(await command.ExecuteScalarAsync())!, Is.EqualTo(42).Within(0.01));
    }

    [Test]
    public async Task A_waypoint_far_from_every_road_is_refused()
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => RouteAsync("car", (South, West), (South - 0.045, West)));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.SqlState, Is.EqualTo("RD002"));
            Assert.That(exception.MessageText, Does.StartWith("Waypoint 2 "));
        });
    }

    [Test]
    public async Task A_waypoint_on_an_isolated_road_is_refused()
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => RouteAsync("car", (-33.40, -70.657), (South, West)));

        Assert.That(exception!.SqlState, Is.EqualTo("RD002"));
    }

    [Test]
    public async Task An_unknown_profile_is_refused()
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => RouteAsync("tank", (South, West), (North, West)));

        Assert.That(exception!.SqlState, Is.EqualTo("22023"));
    }

    [Test]
    public async Task Without_road_data_routing_reports_that_it_is_not_set_up()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "DELETE FROM road.segment");

        var route = await Assert.ThrowsAsync<PostgresException>(() => RouteAsync(connection, "car", "true", (South, West), (North, West)));
        await transaction.RollbackAsync();

        Assert.That(route!.SqlState, Is.EqualTo("RD001"));
    }

    [Test]
    public async Task The_matrix_holds_every_ordered_pair_and_zero_between_waypoints_at_the_same_node()
    {
        (double Lat, double Lon)[] waypoints =
            [(South, West), (South, West + 2.4 * Column), (North, West + 3 * Column), (South + 0.0001, West + 0.0001)];
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT fromwaypoint, towaypoint, seconds FROM road.matrix(@lats, @lons, 'car')", connection);
        command.Parameters.AddWithValue("lats", waypoints.Select(w => w.Lat).ToArray());
        command.Parameters.AddWithValue("lons", waypoints.Select(w => w.Lon).ToArray());

        var seconds = new Dictionary<(int, int), double>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            seconds[(reader.GetInt32(0), reader.GetInt32(1))] = reader.GetDouble(2);
        }

        Assert.Multiple(() =>
        {
            Assert.That(seconds, Has.Count.EqualTo(12));
            Assert.That(seconds[(1, 4)], Is.Zero);
            Assert.That(seconds[(4, 1)], Is.Zero);
            Assert.That(seconds[(1, 2)], Is.EqualTo(100 + CarStop));
            Assert.That(seconds[(2, 3)], Is.EqualTo(150 + CarStop));
            Assert.That(seconds[(1, 3)], Is.EqualTo(250 + CarStop));
        });
    }

    [Test]
    public async Task The_matrix_of_a_truck_through_a_street_closed_to_it_holds_the_driving_time()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "UPDATE road.segment SET truckfwd = 1000, truckrev = 1000 WHERE id >= 200");
        await using var command = new NpgsqlCommand(
            "SELECT seconds FROM road.matrix(@lats, @lons, 'truck') WHERE fromwaypoint = 1 AND towaypoint = 2", connection);
        command.Parameters.AddWithValue("lats", new[] { Middle, Middle });
        command.Parameters.AddWithValue("lons", new[] { West + 0.9 * Column, West + 2.1 * Column });
        var seconds = (double)(await command.ExecuteScalarAsync())!;
        await transaction.RollbackAsync();

        Assert.That(seconds, Is.EqualTo(50 + HeavyStop));
    }

    private async Task<double> DelayAsync((double Lat, double Lon) from, (double Lat, double Lon) to, bool forwards, int wholeSegmentsBetween)
    {
        var route = (await RouteAsync("car", from, to))[0];
        var first = await FractionAsync(from);
        var last = await FractionAsync(to);
        var driven = forwards ? 1 - first + last : first + 1 - last;
        return route.DurationSeconds - CarStop - 50 * (driven + wholeSegmentsBetween);
    }

    private async Task<double> FractionAsync((double Lat, double Lon) point)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT fraction FROM road.snap(@lat, @lon, 'car')", connection);
        command.Parameters.AddWithValue("lat", point.Lat);
        command.Parameters.AddWithValue("lon", point.Lon);
        return (double)(await command.ExecuteScalarAsync())!;
    }

    private async Task<long?> SnapAsync(double latitude, double longitude, string profile, double? heading = null)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT segment FROM road.snap(@lat, @lon, @profile, NULL, @heading)", connection);
        command.Parameters.Add(new NpgsqlParameter("heading", NpgsqlTypes.NpgsqlDbType.Double) { Value = (object?)heading ?? DBNull.Value });
        command.Parameters.AddWithValue("lat", latitude);
        command.Parameters.AddWithValue("lon", longitude);
        command.Parameters.AddWithValue("profile", profile);
        return (long?)await command.ExecuteScalarAsync();
    }

    private Task<List<RouteLeg>> RouteAsync(string profile, params (double Lat, double Lon)[] waypoints)
        => RouteAsync(profile, "true", waypoints);

    private async Task<List<RouteLeg>> RouteAsync(string profile, string probe, params (double Lat, double Lon)[] waypoints)
    {
        await using var connection = await OpenAsync();
        return await RouteAsync(connection, profile, probe, waypoints);
    }

    private static async Task<List<RouteLeg>> RouteAsync(NpgsqlConnection connection, string profile, string probe, params (double Lat, double Lon)[] waypoints)
    {
        await using var command = new NpgsqlCommand(
            $"""
            SELECT leg, distancem, durations, ST_M(ST_StartPoint(geom)), ST_M(ST_EndPoint(geom)), ST_NPoints(geom), {probe},
                   (SELECT coalesce(bool_and(m >= previous), true)
                    FROM (SELECT ST_M(p.geom) AS m, lag(ST_M(p.geom)) OVER (ORDER BY p.path) AS previous FROM ST_DumpPoints(r.geom) p) v
                    WHERE previous IS NOT NULL)
            FROM road.route(@lats, @lons, @profile) r
            ORDER BY leg
            """, connection);
        command.Parameters.AddWithValue("lats", waypoints.Select(w => w.Lat).ToArray());
        command.Parameters.AddWithValue("lons", waypoints.Select(w => w.Lon).ToArray());
        command.Parameters.AddWithValue("profile", profile);

        var legs = new List<RouteLeg>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            legs.Add(new RouteLeg(reader.GetInt32(0), reader.GetDouble(1), reader.GetDouble(2), reader.GetDouble(3), reader.GetDouble(4),
                reader.GetInt32(5), reader.GetBoolean(6), reader.GetBoolean(7)));
        }
        return legs;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await ExecuteAsync(connection, sql);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private sealed record RouteLeg(int Leg, double DistanceMeters, double DurationSeconds, double FirstMeasure, double LastMeasure,
        int Points, bool Probe, bool MeasuresNeverDecrease);
}

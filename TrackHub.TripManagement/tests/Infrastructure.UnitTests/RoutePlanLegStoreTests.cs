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
using Microsoft.EntityFrameworkCore;
using TrackHub.TripManagement.Domain.Constants;
using TrackHub.TripManagement.Domain.Models;
using TrackHub.TripManagement.Domain.Records;
using TrackHub.TripManagement.Infrastructure.TripDB;
using TrackHub.TripManagement.Infrastructure.TripDB.Entities;
using TrackHub.TripManagement.Infrastructure.TripDB.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class RoutePlanLegStoreTests
{
    private const double StartLatitude = 4.60;
    private const double Longitude = -74.10;
    private const double TenKilometresNorth = 10_000 / 110_574d;

    private static readonly Guid TripId = Guid.NewGuid();
    private static readonly Guid StopId = Guid.NewGuid();

    private ThrowawayDatabase _database = null!;

    [SetUp]
    public async Task SetUp()
    {
        _database = await TripDatabase.CreateAsync();
        await using var context = TripDatabase.Context(_database);
        context.Trips.Add(WriterTestData.Trip(TripId, "TRIP-LEGS"));
        context.TripStops.Add(WriterTestData.Stop(StopId, TripId, TripStopStatuses.Pending));
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Test]
    public async Task A_position_on_the_stored_leg_reads_the_time_left_and_its_distance_from_the_route()
    {
        var planId = await AddCurrentPlanAsync();
        await using var context = TripDatabase.Context(_database);
        var store = new RoutePlanLegStore(context);
        await store.SaveAsync(TripId, planId, WriterTestData.AccountId, [Leg(600)], CancellationToken.None);

        var onRoute = await store.GetProgressAsync(
            TripId, WriterTestData.AccountId, StopId, StartLatitude + 0.4 * TenKilometresNorth, Longitude, CancellationToken.None);
        var aside = await store.GetProgressAsync(
            TripId, WriterTestData.AccountId, StopId, StartLatitude + 0.4 * TenKilometresNorth, Longitude + 0.002704, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(onRoute!.Value.RemainingSeconds, Is.EqualTo(360).Within(0.5));
            Assert.That(onRoute.Value.OffRouteMeters, Is.EqualTo(0).Within(0.5));
            Assert.That(onRoute.Value.CorridorMeters, Is.EqualTo(500));
            Assert.That(aside!.Value.RemainingSeconds, Is.EqualTo(360).Within(0.5));
            Assert.That(aside.Value.OffRouteMeters, Is.EqualTo(300).Within(3));
        });
    }

    [Test]
    public async Task A_new_plan_replaces_the_legs_of_the_trips_earlier_plans()
    {
        var first = await AddCurrentPlanAsync();
        await using var context = TripDatabase.Context(_database);
        var store = new RoutePlanLegStore(context);
        await store.SaveAsync(TripId, first, WriterTestData.AccountId, [Leg(600)], CancellationToken.None);

        var second = await AddCurrentPlanAsync();
        await store.SaveAsync(TripId, second, WriterTestData.AccountId, [Leg(900)], CancellationToken.None);

        var stored = await context.Database
            .SqlQuery<int>($"SELECT durationseconds AS \"Value\" FROM trip.route_plan_legs")
            .ToListAsync();
        var progress = await store.GetProgressAsync(TripId, WriterTestData.AccountId, StopId, StartLatitude, Longitude, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo(new[] { 900 }));
            Assert.That(progress!.Value.RemainingSeconds, Is.EqualTo(900).Within(0.5));
        });
    }

    [Test]
    public async Task Without_a_stored_leg_or_for_another_account_there_is_no_progress()
    {
        var planId = await AddCurrentPlanAsync();
        await using var context = TripDatabase.Context(_database);
        var store = new RoutePlanLegStore(context);

        var none = await store.GetProgressAsync(TripId, WriterTestData.AccountId, StopId, StartLatitude, Longitude, CancellationToken.None);
        await store.SaveAsync(TripId, planId, WriterTestData.AccountId, [Leg(600)], CancellationToken.None);
        var otherAccount = await store.GetProgressAsync(TripId, Guid.NewGuid(), StopId, StartLatitude, Longitude, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(none, Is.Null);
            Assert.That(otherAccount, Is.Null);
        });
    }

    private async Task<Guid> AddCurrentPlanAsync()
    {
        await using var context = TripDatabase.Context(_database);
        var plan = new RoutePlan
        {
            AccountId = WriterTestData.AccountId,
            TripId = TripId,
            Provider = RoutePlanProviders.Local,
            CorridorMeters = 500,
            ComputedAt = DateTimeOffset.UtcNow,
            Status = RoutePlanStatuses.Ready,
        };
        context.RoutePlans.Add(plan);
        var trip = await context.Trips.AsTracking().SingleAsync(t => t.TripId == TripId);
        trip.RoutePlanId = plan.RoutePlanId;
        await context.SaveChangesAsync();
        return plan.RoutePlanId;
    }

    private static RoutePlanLegDto Leg(int seconds)
        => new(0, StopId, 10_000, seconds,
        [
            new TimedCoordinateVm(StartLatitude, Longitude, 0),
            new TimedCoordinateVm(StartLatitude + TenKilometresNorth, Longitude, seconds),
        ]);
}

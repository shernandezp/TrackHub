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
using TrackHub.TripManagement.Application.TripStops.Queries.SuggestOrder;
using TrackHub.TripManagement.Domain.Exceptions;

namespace TrackHub.TripManagement.Application.UnitTests;

[TestFixture]
public class SuggestTripStopOrderQueryHandlerTests
{
    private static readonly Guid First = Guid.Parse("a0000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid Third = Guid.Parse("a0000000-0000-0000-0000-000000000003");
    private static readonly Guid Fourth = Guid.Parse("a0000000-0000-0000-0000-000000000004");

    private static readonly double[,] ReversedIsBest =
    {
        { 0, 10, 10, 1 },
        { 10, 0, 10, 10 },
        { 10, 1, 0, 10 },
        { 10, 10, 1, 0 },
    };

    private Mock<ITripReader> _reader = null!;
    private Mock<IRoutingProfileResolver> _profiles = null!;
    private Mock<IRouteMatrixProvider> _matrix = null!;
    private IReadOnlyCollection<CoordinateVm>? _asked;

    [SetUp]
    public void SetUp()
    {
        _reader = new Mock<ITripReader>();
        _profiles = new Mock<IRoutingProfileResolver>();
        _matrix = new Mock<IRouteMatrixProvider>();
        _asked = null;
        _profiles
            .Setup(p => p.ResolveAsync(TestFactory.AccountId, TestFactory.TransporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(RoutingProfiles.Motorcycle);
        _matrix
            .Setup(m => m.GetMatrixAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), RoutingProfiles.Motorcycle, It.IsAny<CancellationToken>()))
            .Callback((IReadOnlyCollection<CoordinateVm> waypoints, string _, CancellationToken _) => _asked = waypoints)
            .ReturnsAsync(ReversedIsBest);
    }

    [Test]
    public async Task Without_a_provider_that_can_order_stops_the_request_is_refused()
    {
        WithStops(Pending(First, 1), Pending(Second, 2), Pending(Third, 3));

        var exception = await Assert.ThrowsAsync<ValidationException>(() => Handler(withMatrix: false).Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None));

        Assert.That(exception!.Code, Is.EqualTo(TripErrorCodes.StopOrderUnavailable));
    }

    [Test]
    public async Task A_finished_trip_is_refused()
    {
        WithStops(TripStatuses.Completed, Pending(First, 1), Pending(Second, 2), Pending(Third, 3));

        var exception = await Assert.ThrowsAsync<ValidationException>(() => Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None));

        Assert.That(exception!.Code, Is.EqualTo(TripErrorCodes.TripAlreadyTerminal));
    }

    [Test]
    public async Task Too_few_pending_stops_return_the_current_order_without_a_matrix()
    {
        WithStops(Pending(Second, 2), Pending(First, 1));

        var kept = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None);
        WithStops(Pending(First, 1));
        var single = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId, KeepLastStop: false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(kept.OrderedStopIds, Is.EqualTo(new[] { First, Second }));
            Assert.That(kept.Improved, Is.False);
            Assert.That(single.OrderedStopIds, Is.EqualTo(new[] { First }));
            Assert.That(single.Improved, Is.False);
        });
        _matrix.VerifyNoOtherCalls();
    }

    [Test]
    public async Task All_stops_pending_are_ordered_from_the_trip_origin()
    {
        WithStops(Pending(First, 1), Pending(Second, 2), Pending(Third, 3));

        var suggestion = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId, KeepLastStop: false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_asked!.First().Latitude, Is.EqualTo(TestFactory.Trip().OriginLatitude));
            Assert.That(_asked, Has.Count.EqualTo(4));
            Assert.That(suggestion.OrderedStopIds, Is.EqualTo(new[] { Third, Second, First }));
            Assert.That(suggestion.CurrentDurationSeconds, Is.EqualTo(30));
            Assert.That(suggestion.SuggestedDurationSeconds, Is.EqualTo(3));
            Assert.That(suggestion.Improved, Is.True);
            Assert.That(suggestion.WindowsIgnored, Is.False);
        });
    }

    [Test]
    public async Task Only_pending_stops_move_and_the_last_visited_stop_is_the_start()
    {
        WithStops(
            TestFactory.Stop(TripStopStatuses.Departed, 1, First) with { Latitude = 5.5 },
            Pending(Second, 2), Pending(Third, 3), Pending(Fourth, 4));

        var suggestion = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId, KeepLastStop: false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_asked!.First().Latitude, Is.EqualTo(5.5));
            Assert.That(suggestion.OrderedStopIds, Is.EqualTo(new[] { First, Fourth, Third, Second }));
        });
    }

    [Test]
    public async Task With_the_last_stop_kept_it_stays_last()
    {
        WithStops(Pending(First, 1), Pending(Second, 2), Pending(Third, 3));

        var suggestion = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None);

        Assert.That(suggestion.OrderedStopIds.Last(), Is.EqualTo(Third));
    }

    [Test]
    public async Task A_planned_arrival_window_on_a_pending_stop_is_reported_as_ignored()
    {
        WithStops(Pending(First, 1), Pending(Second, 2) with { PlannedArrivalTo = DateTimeOffset.UtcNow.AddHours(2) }, Pending(Third, 3));

        var suggestion = await Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None);

        Assert.That(suggestion.WindowsIgnored, Is.True);
    }

    [Test]
    public async Task A_stop_the_road_data_cannot_reach_is_a_routing_failure_with_its_code()
    {
        WithStops(Pending(First, 1), Pending(Second, 2), Pending(Third, 3));
        _matrix
            .Setup(m => m.GetMatrixAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RoutingUnavailableException(TripErrorCodes.RoutingUnavailable, "Waypoint 2 has no usable road within 2 km"));

        var exception = await Assert.ThrowsAsync<ValidationException>(() => Handler().Handle(new SuggestTripStopOrderQuery(TestFactory.TripId), CancellationToken.None));

        Assert.That(exception!.Code, Is.EqualTo(TripErrorCodes.RoutingUnavailable));
    }

    private static TripStopVm Pending(Guid stopId, int sequence) => TestFactory.Stop(TripStopStatuses.Pending, sequence, stopId);

    private void WithStops(params TripStopVm[] stops) => WithStops(TripStatuses.InProgress, stops);

    private void WithStops(string tripStatus, params TripStopVm[] stops)
        => _reader
            .Setup(r => r.GetTripDetailAsync(TestFactory.TripId, TestFactory.AccountId, It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TripDetailVm(TestFactory.Trip(tripStatus), stops, null, null, [], []));

    private SuggestTripStopOrderQueryHandler Handler(bool withMatrix = true)
        => new(_reader.Object, _profiles.Object, TestFactory.UserReader().Object, TestFactory.User().Object, withMatrix ? _matrix.Object : null);
}

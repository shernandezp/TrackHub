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

using Microsoft.Extensions.Options;
using Moq;
using TrackHub.TripManagement.Domain.Constants;
using TrackHub.TripManagement.Domain.Exceptions;
using TrackHub.TripManagement.Domain.Interfaces;
using TrackHub.TripManagement.Domain.Models;
using TrackHub.TripManagement.Infrastructure.RoutingApi;

namespace Infrastructure.UnitTests;

[TestFixture]
public class LocalRoutingProviderTests
{
    private static readonly CoordinateVm A = new(4.60, -74.08);
    private static readonly CoordinateVm B = new(4.65, -74.09);
    private static readonly CoordinateVm C = new(4.70, -74.10);

    private Mock<IRoadNetwork> _roads = null!;

    [SetUp]
    public void SetUp() => _roads = new Mock<IRoadNetwork>();

    [Test]
    public async Task A_route_joins_its_legs_once_at_each_stop_and_adds_them_up()
    {
        _roads
            .Setup(r => r.RouteAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), null, RoutingProfiles.Truck, TimeSpan.FromSeconds(30), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new RoadLegVm(0, 6000.4, 600.4, [Timed(A, 0), Timed(B, 600.4)]),
                new RoadLegVm(1, 7000.4, 700.4, [Timed(B, 0), Timed(C, 700.4)]),
            ]);

        var route = await Provider().GetRouteAsync([A, B, C], RoutingProfiles.Truck, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(route.Geometry, Is.EqualTo(new[] { A, B, C }));
            Assert.That(route.DistanceMeters, Is.EqualTo(13000.8).Within(1e-6));
            Assert.That(route.DurationSeconds, Is.EqualTo(1301));
            Assert.That(route.Legs, Is.EqualTo(new[] { new RouteLegVm(0, 6000.4, 600), new RouteLegVm(1, 7000.4, 700) }));
            Assert.That(route.LegPaths.Select(p => p.Index), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(route.LegPaths.Last().Points.Last().ElapsedSeconds, Is.EqualTo(700.4));
        });
    }

    [Test]
    public async Task A_route_needs_two_waypoints_and_no_more_than_the_configured_maximum()
    {
        var provider = Provider(o => o.MaxWaypoints = 2);

        var tooFew = await Assert.ThrowsAsync<RoutingUnavailableException>(() => provider.GetRouteAsync([A], RoutingProfiles.Car, CancellationToken.None));
        var tooMany = await Assert.ThrowsAsync<RoutingUnavailableException>(() => provider.GetRouteAsync([A, B, C], RoutingProfiles.Car, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(tooFew!.ErrorCode, Is.EqualTo(TripErrorCodes.RoutingUnavailable));
            Assert.That(tooMany!.ErrorCode, Is.EqualTo(TripErrorCodes.RoutingUnavailable));
        });
        _roads.VerifyNoOtherCalls();
    }

    [Test]
    public async Task A_summary_is_the_total_of_a_two_point_route()
    {
        _roads
            .Setup(r => r.RouteAsync(It.Is<IReadOnlyCollection<CoordinateVm>>(w => w.SequenceEqual(new[] { A, C })), 270d, RoutingProfiles.Bus,
                It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RoadLegVm(0, 12000, 899.6, [Timed(A, 0), Timed(C, 899.6)])]);

        var summary = await Provider(o => o.BackgroundRequestsPerWindow = 100_000).GetSummaryAsync(A, 270, C, RoutingProfiles.Bus, CancellationToken.None);

        Assert.That(summary, Is.EqualTo(new RouteSummaryVm(12000, 900)));
    }

    [Test]
    public async Task A_summary_past_the_background_budget_is_refused_without_a_query()
    {
        var provider = Provider(o =>
        {
            o.BackgroundRequestsPerWindow = 1;
            o.BackgroundWindowSeconds = 3600;
        });
        _roads
            .Setup(r => r.RouteAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), It.IsAny<double?>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RoadLegVm(0, 1, 1, [Timed(A, 0), Timed(C, 1)])]);

        try
        {
            await provider.GetSummaryAsync(A, null, C, RoutingProfiles.Car, CancellationToken.None);
        }
        catch (RoutingUnavailableException)
        {
        }
        var refused = await Assert.ThrowsAsync<RoutingUnavailableException>(() => provider.GetSummaryAsync(A, null, C, RoutingProfiles.Car, CancellationToken.None));

        Assert.That(refused!.ErrorCode, Is.EqualTo(TripErrorCodes.RoutingUnavailable));
        _roads.Verify(
            r => r.RouteAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), It.IsAny<double?>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
            Times.AtMostOnce);
    }

    [Test]
    public void The_window_refuses_after_its_allowance()
    {
        var budget = new RollingRequestBudget();

        Assert.Multiple(() =>
        {
            Assert.That(budget.TryConsume(2, 3600), Is.True);
            Assert.That(budget.TryConsume(2, 3600), Is.True);
            Assert.That(budget.TryConsume(2, 3600), Is.False);
        });
    }

    [Test]
    public async Task A_road_data_failure_reaches_the_caller_with_its_code()
    {
        _roads
            .Setup(r => r.RouteAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), It.IsAny<double?>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RoutingUnavailableException(TripErrorCodes.RoutingNotConfigured, "No road data is loaded"));

        var exception = await Assert.ThrowsAsync<RoutingUnavailableException>(() => Provider().GetRouteAsync([A, B], RoutingProfiles.Car, CancellationToken.None));

        Assert.That(exception!.ErrorCode, Is.EqualTo(TripErrorCodes.RoutingNotConfigured));
    }

    [Test]
    public async Task The_matrix_comes_from_the_road_data()
    {
        var seconds = new double[,] { { 0, 60 }, { 70, 0 } };
        _roads
            .Setup(r => r.MatrixAsync(It.IsAny<IReadOnlyCollection<CoordinateVm>>(), RoutingProfiles.Motorcycle, It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(seconds);
        var provider = Provider();

        Assert.Multiple(async () =>
        {
            Assert.That(await provider.GetMatrixAsync([A, B], RoutingProfiles.Motorcycle, CancellationToken.None), Is.SameAs(seconds));
            Assert.That(provider.Name, Is.EqualTo(RoutePlanProviders.Local));
            Assert.That(provider.IsConfigured, Is.True);
        });
    }

    private LocalRoutingProvider Provider(Action<RoutingOptions>? configure = null)
    {
        var options = new RoutingOptions { Provider = RoutePlanProviders.Local };
        configure?.Invoke(options);
        return new LocalRoutingProvider(_roads.Object, Options.Create(options));
    }

    private static TimedCoordinateVm Timed(CoordinateVm point, double seconds) => new(point.Latitude, point.Longitude, seconds);
}

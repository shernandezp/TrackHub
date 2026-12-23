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

namespace TrackHub.TripManagement.Infrastructure.RoutingApi;

public sealed class LocalRoutingProvider(IRoadNetwork roads, IOptions<RoutingOptions> options) : IRoutingProvider, IRouteMatrixProvider
{
    private static readonly RollingRequestBudget BackgroundBudget = new();

    public string Name => RoutePlanProviders.Local;

    public bool IsConfigured => true;

    public async Task<RouteResultVm> GetRouteAsync(IReadOnlyCollection<CoordinateVm> waypoints, string profile, CancellationToken cancellationToken)
    {
        var routing = options.Value;
        if (waypoints is null || waypoints.Count < 2)
        {
            throw new RoutingUnavailableException(TripErrorCodes.RoutingUnavailable, "A route needs at least two waypoints.");
        }

        if (waypoints.Count > routing.MaxWaypoints)
        {
            throw new RoutingUnavailableException(
                TripErrorCodes.RoutingUnavailable,
                $"The route has {waypoints.Count} waypoints, above the configured maximum of {routing.MaxWaypoints}.");
        }

        var legs = await roads.RouteAsync(waypoints, null, profile, Timeout(routing), cancellationToken);

        var geometry = new List<CoordinateVm>();
        foreach (var leg in legs)
        {
            geometry.AddRange(leg.Points.Skip(geometry.Count == 0 ? 0 : 1).Select(p => new CoordinateVm(p.Latitude, p.Longitude)));
        }

        return new RouteResultVm(
            geometry,
            legs.Sum(l => l.DistanceMeters),
            (int)Math.Round(legs.Sum(l => l.DurationSeconds)),
            [.. legs.Select(l => new RouteLegVm(l.Index, l.DistanceMeters, (int)Math.Round(l.DurationSeconds)))])
        {
            LegPaths = [.. legs.Select(l => new RouteLegPathVm(l.Index, l.Points))],
        };
    }

    public async Task<RouteSummaryVm> GetSummaryAsync(CoordinateVm from, double? heading, CoordinateVm to, string profile, CancellationToken cancellationToken)
    {
        var routing = options.Value;
        if (!BackgroundBudget.TryConsume(routing.BackgroundRequestsPerWindow, routing.BackgroundWindowSeconds))
        {
            throw new RoutingUnavailableException(
                TripErrorCodes.RoutingUnavailable,
                $"The background routing budget of {Math.Max(1, routing.BackgroundRequestsPerWindow)} request(s) per {Math.Max(1, routing.BackgroundWindowSeconds)} second(s) is exhausted.");
        }

        var legs = await roads.RouteAsync([from, to], heading, profile, Timeout(routing), cancellationToken);
        return new RouteSummaryVm(legs.Sum(l => l.DistanceMeters), (int)Math.Round(legs.Sum(l => l.DurationSeconds)));
    }

    public Task<double[,]> GetMatrixAsync(IReadOnlyCollection<CoordinateVm> waypoints, string profile, CancellationToken cancellationToken)
        => roads.MatrixAsync(waypoints, profile, Timeout(options.Value), cancellationToken);

    private static TimeSpan Timeout(RoutingOptions routing) => TimeSpan.FromSeconds(Math.Max(1, routing.TimeoutSeconds));
}

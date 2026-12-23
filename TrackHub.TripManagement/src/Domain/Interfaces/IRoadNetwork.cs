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

namespace TrackHub.TripManagement.Domain.Interfaces;

/// <summary>The road data in the platform's own database. Every failure is a <see cref="Exceptions.RoutingUnavailableException"/>.</summary>
public interface IRoadNetwork
{
    /// <summary><paramref name="heading"/> is the direction of travel at the first waypoint, in degrees clockwise from north, when known.</summary>
    Task<IReadOnlyCollection<RoadLegVm>> RouteAsync(
        IReadOnlyCollection<CoordinateVm> waypoints, double? heading, string profile, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>Seconds from each waypoint to each other one, indexed by their position in <paramref name="waypoints"/>.</summary>
    Task<double[,]> MatrixAsync(
        IReadOnlyCollection<CoordinateVm> waypoints, string profile, TimeSpan timeout, CancellationToken cancellationToken);
}

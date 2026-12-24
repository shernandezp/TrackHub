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

public interface IRoutePlanLegStore
{
    /// <summary>Stores the legs of a plan and removes those of the trip's earlier plans.</summary>
    Task SaveAsync(
        Guid tripId, Guid routePlanId, Guid accountId, IReadOnlyCollection<RoutePlanLegDto> legs, CancellationToken cancellationToken);

    /// <summary>Where a position stands on the stored leg to a stop of the trip's current plan; null when no leg is stored.</summary>
    Task<RouteProgressVm?> GetProgressAsync(
        Guid tripId, Guid accountId, Guid tripStopId, double latitude, double longitude, CancellationToken cancellationToken);
}

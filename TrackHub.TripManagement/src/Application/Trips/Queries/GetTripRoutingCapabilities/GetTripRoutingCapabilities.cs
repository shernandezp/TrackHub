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

namespace TrackHub.TripManagement.Application.Trips.Queries.GetTripRoutingCapabilities;

/// <summary>What this deployment's routing provider offers, so a screen shows only what works.</summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Read)]
[RequireFeature(FeatureKeys.TripManagement)]
public readonly record struct GetTripRoutingCapabilitiesQuery : IRequest<RoutingCapabilitiesVm>;

public sealed class GetTripRoutingCapabilitiesQueryHandler(
    IRoutingProvider routingProvider,
    IRouteMatrixProvider? matrix = null) : IRequestHandler<GetTripRoutingCapabilitiesQuery, RoutingCapabilitiesVm>
{
    public Task<RoutingCapabilitiesVm> Handle(GetTripRoutingCapabilitiesQuery request, CancellationToken cancellationToken)
        => Task.FromResult(new RoutingCapabilitiesVm(routingProvider.Name, matrix is not null));
}

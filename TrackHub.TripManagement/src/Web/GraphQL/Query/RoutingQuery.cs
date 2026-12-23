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

using TrackHub.TripManagement.Application.Trips.Queries.GetTripRoutingCapabilities;
using TrackHub.TripManagement.Application.TripStops.Queries.SuggestOrder;

namespace TrackHub.TripManagement.Web.GraphQL.Query;

public partial class Query
{
    public async Task<RoutingCapabilitiesVm> GetTripRoutingCapabilities([Service] ISender sender, CancellationToken cancellationToken)
        => await sender.Send(new GetTripRoutingCapabilitiesQuery(), cancellationToken);

    public async Task<StopOrderSuggestionVm> SuggestTripStopOrder(
        [Service] ISender sender, Guid tripId, bool keepLastStop = true, CancellationToken cancellationToken = default)
        => await sender.Send(new SuggestTripStopOrderQuery(tripId, keepLastStop), cancellationToken);
}

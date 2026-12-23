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

namespace TrackHub.TripManagement.Infrastructure.TripDB.Readers;

public sealed class RoutingProfileResolver(IApplicationDbContext context) : IRoutingProfileResolver
{
    public async Task<string> ResolveAsync(Guid accountId, Guid transporterId, CancellationToken cancellationToken)
    {
        var typeId = await context.Transporters
            .Where(t => t.TransporterId == transporterId && t.AccountId == accountId)
            .Select(t => (short?)t.TransporterTypeId)
            .FirstOrDefaultAsync(cancellationToken);

        return typeId is { } type ? RoutingProfiles.ForTransporterType(type) : RoutingProfiles.Default;
    }
}

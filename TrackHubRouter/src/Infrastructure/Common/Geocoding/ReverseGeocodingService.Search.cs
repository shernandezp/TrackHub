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

using Microsoft.Extensions.Logging;
using TrackHub.Router.Domain.Exceptions;
using TrackHub.Router.Domain.Interfaces.Geocoding;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Infrastructure.Common.Geocoding;

// Address search shares the active provider row and its request rate with reverse geocoding.
public sealed partial class ReverseGeocodingService : IAddressSearchService
{
    private const int MaxMatches = 6;

    public async Task<IReadOnlyList<AddressMatchVm>> SearchAsync(string text, string? countryCode, CancellationToken cancellationToken)
    {
        var connection = await GetActiveConnectionAsync(cancellationToken)
            ?? throw new GeocodingUnavailableException("No active geocoding provider is configured.");

        var searcher = searchers.FirstOrDefault(s => (short)s.Type == connection.Type)
            ?? throw new GeocodingUnavailableException($"The active geocoding provider (type {connection.Type}) cannot search addresses.");

        await ThrottleAsync(connection.RequestsPerSecond, interactive: true, cancellationToken);

        try
        {
            return await searcher.SearchAsync(connection, text.Trim(), countryCode, MaxMatches, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Address search failed.");
            throw new GeocodingUnavailableException("The geocoding service is unavailable.");
        }
    }
}

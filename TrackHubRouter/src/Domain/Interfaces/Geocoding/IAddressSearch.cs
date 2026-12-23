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

using Common.Domain.Enums;
using TrackHub.Router.Domain.Models;
using TrackHub.Router.Domain.Records;

namespace TrackHub.Router.Domain.Interfaces.Geocoding;

// One adapter per GeocodingProviderType, like IReverseGeocoder.
public interface IAddressSearcher
{
    GeocodingProviderType Type { get; }

    Task<IReadOnlyList<AddressMatchVm>> SearchAsync(
        GeocodingProviderConnectionDto connection, string text, string? countryCode, int limit, CancellationToken cancellationToken);
}

public interface IAddressSearchService
{
    /// <summary>
    /// Places matching a typed address through the active provider, the caller's country first.
    /// Throws <see cref="Exceptions.GeocodingUnavailableException"/> when no provider can search.
    /// </summary>
    Task<IReadOnlyList<AddressMatchVm>> SearchAsync(string text, string? countryCode, CancellationToken cancellationToken);
}

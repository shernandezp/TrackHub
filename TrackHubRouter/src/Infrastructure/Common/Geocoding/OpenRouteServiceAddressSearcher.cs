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
using TrackHub.Router.Domain.Interfaces.Geocoding;
using TrackHub.Router.Domain.Models;
using TrackHub.Router.Domain.Records;

namespace TrackHub.Router.Infrastructure.Common.Geocoding;

public sealed class OpenRouteServiceAddressSearcher(IHttpClientFactory httpClientFactory) : IAddressSearcher
{
    public GeocodingProviderType Type => GeocodingProviderType.OpenRouteService;

    public async Task<IReadOnlyList<AddressMatchVm>> SearchAsync(
        GeocodingProviderConnectionDto connection, string text, string? countryCode, int limit, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            return [];
        }

        var requestUri = $"{connection.EndpointUri.TrimEnd('/')}/geocode/search?api_key={Uri.EscapeDataString(connection.ApiKey)}&size={limit}&text={Uri.EscapeDataString(text)}";
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            requestUri += $"&boundary.country={Uri.EscapeDataString(countryCode.ToUpperInvariant())}";
        }

        if (GeocodingExtras.Read(connection.ConfigurationJson).Language is { } language)
        {
            requestUri += $"&lang={Uri.EscapeDataString(language)}";
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        using var document = await GeocodingExtras.SendAsync(httpClientFactory, request, connection.TimeoutSeconds, cancellationToken);
        if (!document.RootElement.TryGetProperty("features", out var features) || features.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var matches = new List<AddressMatchVm>();
        foreach (var feature in features.EnumerateArray())
        {
            // GeoJSON order: longitude first.
            if (feature.TryGetProperty("properties", out var properties)
                && properties.TryGetProperty("label", out var name) && name.GetString() is { Length: > 0 } label
                && feature.TryGetProperty("geometry", out var geometry)
                && geometry.TryGetProperty("coordinates", out var coordinates) && coordinates.GetArrayLength() >= 2)
            {
                matches.Add(new AddressMatchVm(label, coordinates[1].GetDouble(), coordinates[0].GetDouble()));
            }
        }

        return matches;
    }
}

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

using System.Globalization;
using Common.Domain.Enums;
using TrackHub.Router.Domain.Interfaces.Geocoding;
using TrackHub.Router.Domain.Models;
using TrackHub.Router.Domain.Records;

namespace TrackHub.Router.Infrastructure.Common.Geocoding;

public sealed class NominatimAddressSearcher(IHttpClientFactory httpClientFactory) : IAddressSearcher
{
    public GeocodingProviderType Type => GeocodingProviderType.Nominatim;

    public async Task<IReadOnlyList<AddressMatchVm>> SearchAsync(
        GeocodingProviderConnectionDto connection, string text, string? countryCode, int limit, CancellationToken cancellationToken)
    {
        var requestUri = $"{connection.EndpointUri.TrimEnd('/')}/search?format=jsonv2&limit={limit}&q={Uri.EscapeDataString(text)}";
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            requestUri += $"&countrycodes={Uri.EscapeDataString(countryCode.ToLowerInvariant())}";
        }

        var extras = GeocodingExtras.Read(connection.ConfigurationJson);
        if (extras.Email is not null)
        {
            requestUri += $"&email={Uri.EscapeDataString(extras.Email)}";
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation("User-Agent", extras.UserAgent ?? "TrackHub");
        if (extras.Language is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", extras.Language);
        }

        using var document = await GeocodingExtras.SendAsync(httpClientFactory, request, connection.TimeoutSeconds, cancellationToken);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var matches = new List<AddressMatchVm>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("display_name", out var name) && name.GetString() is { Length: > 0 } label
                && item.TryGetProperty("lat", out var lat) && item.TryGetProperty("lon", out var lon)
                && double.TryParse(lat.GetString(), CultureInfo.InvariantCulture, out var latitude)
                && double.TryParse(lon.GetString(), CultureInfo.InvariantCulture, out var longitude))
            {
                matches.Add(new AddressMatchVm(label, latitude, longitude));
            }
        }

        return matches;
    }
}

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

namespace TrackHub.Router.Infrastructure.Common.Geocoding;

// The optional extras of a provider row's ConfigurationJson, and the bounded request both searchers send.
internal readonly record struct GeocodingExtras(string? UserAgent, string? Email, string? Language)
{
    public static GeocodingExtras Read(string? configurationJson)
    {
        if (string.IsNullOrWhiteSpace(configurationJson))
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(configurationJson);
            return new(Text(document.RootElement, "userAgent"), Text(document.RootElement, "email"), Text(document.RootElement, "language"));
        }
        catch (JsonException)
        {
            return default;
        }
    }

    public static async Task<JsonDocument> SendAsync(
        IHttpClientFactory httpClientFactory, HttpRequestMessage request, int timeoutSeconds, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds <= 0 ? 5 : timeoutSeconds));

        using var response = await httpClientFactory.CreateClient(NominatimReverseGeocoder.HttpClientName).SendAsync(request, timeout.Token);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        return await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
    }

    private static string? Text(JsonElement root, string name)
        => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && value.GetString() is { Length: > 0 } text ? text : null;
}

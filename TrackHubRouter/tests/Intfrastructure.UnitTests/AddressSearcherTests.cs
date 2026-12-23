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
using System.Net;
using TrackHub.Router.Domain.Records;
using TrackHub.Router.Infrastructure.Common.Geocoding;

namespace TrackHub.Router.Infrastructure.Tests;

[TestFixture]
public class AddressSearcherTests
{
    private static GeocodingProviderConnectionDto Connection(GeocodingProviderType type, string? apiKey = null)
        => new(Guid.NewGuid(), (short)type, "https://geocoder.example/", apiKey, 1, 5, null);

    private static (IHttpClientFactory Factory, StubHandler Handler) Http(string payload)
    {
        var handler = new StubHandler(payload, HttpStatusCode.OK);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, disposeHandler: false));
        return (factory.Object, handler);
    }

    [Test]
    public async Task Nominatim_ReturnsLabelAndCoordinates_AndAsksForTheCallersCountry()
    {
        var (factory, handler) = Http("""
            [
              { "display_name": "Calle 26 #59-51, Bogotá, Colombia", "lat": "4.6486", "lon": "-74.1014" },
              { "display_name": "", "lat": "1", "lon": "2" }
            ]
            """);

        var matches = await new NominatimAddressSearcher(factory).SearchAsync(Connection(GeocodingProviderType.Nominatim), "Calle 26 #59-51", "CO", 6, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(matches, Has.Count.EqualTo(1));
            Assert.That(matches[0].Label, Is.EqualTo("Calle 26 #59-51, Bogotá, Colombia"));
            Assert.That(matches[0].Latitude, Is.EqualTo(4.6486));
            Assert.That(matches[0].Longitude, Is.EqualTo(-74.1014));
            Assert.That(handler.LastRequestUri!.AbsoluteUri, Does.Contain("/search?format=jsonv2&limit=6&q=Calle%2026%20%2359-51&countrycodes=co"));
        });
    }

    [Test]
    public async Task OpenRouteService_ReadsGeoJsonLongitudeFirst_AndNeedsAKey()
    {
        var (factory, handler) = Http("""
            { "features": [ { "geometry": { "coordinates": [-75.5636, 6.2518] }, "properties": { "label": "Medellín, Antioquia, Colombia" } } ] }
            """);
        var searcher = new OpenRouteServiceAddressSearcher(factory);

        var matches = await searcher.SearchAsync(Connection(GeocodingProviderType.OpenRouteService, "key"), "Medellín", "co", 6, CancellationToken.None);
        var withoutKey = await searcher.SearchAsync(Connection(GeocodingProviderType.OpenRouteService), "Medellín", "co", 6, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(matches.Single(), Is.EqualTo(new Domain.Models.AddressMatchVm("Medellín, Antioquia, Colombia", 6.2518, -75.5636)));
            Assert.That(handler.LastRequestUri!.ToString(), Does.Contain("boundary.country=CO"));
            Assert.That(withoutKey, Is.Empty);
        });
    }

    private sealed class StubHandler(string payload, HttpStatusCode status) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(payload) });
        }
    }
}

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

using System.Text.Json;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Domain.Records;
using TrackHub.Router.Infrastructure.Plaspy.Models;
using TrackHub.Router.Infrastructure.Tests;

namespace TrackHub.Router.Infrastructure.Plaspy.Tests;

[TestFixture]
public class DocumentedUnitsTests : PositionReaderTestsBase<PositionReader>
{
    private readonly CredentialTokenDto _credential = new(Guid.NewGuid(), "https://api.plaspy.com", "dispatch@example.com", "unused", "api-key", null, null, null, null, null);
    private HttpClient _httpClient = null!;

    protected override PositionReader CreatePositionReader(ICredentialHttpClientFactory httpClientFactory, IHttpClientService httpClientService)
        => new(httpClientFactory, httpClientService, Mock.Of<ICredentialWriter>(), SessionStoreMock.Object);

    [SetUp]
    public async Task SetUp()
    {
        _httpClient = new HttpClient();
        HttpClientFactoryMock.Setup(x => x.CreateClientAsync(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(_httpClient);
        HttpClientServiceMock.Setup(x => x.PostAsync<AuthResult>("api/Auth/Token", It.IsAny<object?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthResult(true, null, null, null, "jwt", "2099-01-01T00:00:00Z"));
        await PositionReader.Init(_credential with { CredentialId = Guid.NewGuid() }, TestCancellationToken);
    }

    [TearDown]
    public void TearDown() => _httpClient.Dispose();

    private void LastLocation(string dateTime, double speed)
        => HttpClientServiceMock.Setup(x => x.GetAsync<LastLocationResponse>("api/devices/dev-1/lastLocation", It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LastLocationResponse(true, null, new Location(dateTime, 4.6, -74.1, speed, 90, null, null)));

    [Test]
    public async Task Speed_IsMetersPerSecond()
    {
        LastLocation("2026-03-01T10:00:00Z", 10);

        var position = await PositionReader.GetDevicePositionAsync(CreateDeviceTransporterVm(serial: "dev-1"), TestCancellationToken);

        Assert.That(position.Speed, Is.EqualTo(36).Within(1e-9));
    }

    [Test]
    public async Task LocationTimes_AreInTheApiUserZone()
    {
        HttpClientServiceMock.Setup(x => x.GetAsync<UsersResponse>("api/users", It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UsersResponse(null, null, [new User("other@example.com", "Asia/Tokyo"), new User("Dispatch@Example.com", "America/Bogota")]));
        LastLocation("2026-03-01T05:00:00", 0);

        var position = await PositionReader.GetDevicePositionAsync(CreateDeviceTransporterVm(serial: "dev-1"), TestCancellationToken);

        Assert.That(position.DeviceDateTime, Is.EqualTo(new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero)));
    }

    [Test]
    public async Task UserZoneNotReadable_FallsBackToUtc_AndIsNotAskedAgain()
    {
        HttpClientServiceMock.Setup(x => x.GetAsync<UsersResponse>("api/users", It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("forbidden", null, System.Net.HttpStatusCode.Forbidden));
        LastLocation("2026-03-01T05:00:00", 0);

        var first = await PositionReader.GetDevicePositionAsync(CreateDeviceTransporterVm(serial: "dev-1"), TestCancellationToken);
        await PositionReader.GetDevicePositionAsync(CreateDeviceTransporterVm(serial: "dev-1"), TestCancellationToken);

        Assert.That(first.DeviceDateTime, Is.EqualTo(new DateTimeOffset(2026, 3, 1, 5, 0, 0, TimeSpan.Zero)));
        HttpClientServiceMock.Verify(x => x.GetAsync<UsersResponse>("api/users", It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task History_IsReadInRangesOfAtMost1440Minutes()
    {
        var bodies = new List<string>();
        HttpClientServiceMock.Setup(x => x.PostAsync<LocationsResponse>("api/devices/dev-1/locations", It.IsAny<object?>(), It.IsAny<CancellationToken>()))
            .Callback((string _, object? body, CancellationToken _) => bodies.Add(JsonSerializer.Serialize(body)))
            .ReturnsAsync(new LocationsResponse(true, null, []));
        var from = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

        await PositionReader.GetPositionAsync(from, from.AddDays(3), CreateDeviceTransporterVm(serial: "dev-1"), TestCancellationToken);

        var ranges = bodies.Select(b => JsonDocument.Parse(b).RootElement)
            .Select(r => (From: r.GetProperty("from").GetDateTimeOffset(), To: r.GetProperty("to").GetDateTimeOffset())).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ranges, Has.Count.EqualTo(3));
            Assert.That(ranges.All(r => r.To - r.From <= TimeSpan.FromMinutes(1440)), Is.True);
            Assert.That((ranges[0].From, ranges[^1].To), Is.EqualTo((from, from.AddDays(3))));
        });
    }
}

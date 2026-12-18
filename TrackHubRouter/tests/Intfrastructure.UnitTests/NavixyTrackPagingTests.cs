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
using TrackHub.Router.Domain.Records;
using TrackHub.Router.Infrastructure.Navixy.Models;
using TrackHub.Router.Infrastructure.Tests;

namespace TrackHub.Router.Infrastructure.Navixy.Tests;

[TestFixture]
public class TrackPagingTests : PositionReaderTestsBase<PositionReader>
{
    private readonly List<string> _sent = [];

    protected override PositionReader CreatePositionReader(ICredentialHttpClientFactory httpClientFactory, IHttpClientService httpClientService)
        => new(httpClientFactory, httpClientService, SessionStoreMock.Object);

    private static TrackPoint Point(string time, double lat) => new(lat, -74.07, 2640, time, 60, 90, null, null, null, null);

    private async Task<List<PositionVm>> Read(params TrackReadResponse[] pages)
    {
        _sent.Clear();
        var credential = new CredentialTokenDto(Guid.NewGuid(), "https://navixy.test", "user", "secret", null, null, null, null, null, null);
        var next = 0;
        HttpClientFactoryMock.Setup(x => x.CreateClientAsync(credential, TestCancellationToken)).Returns(new HttpClient());
        HttpClientServiceMock.Setup(x => x.PostAsync<AuthResponse>(It.IsAny<string>(), It.IsAny<object>(), TestCancellationToken)).ReturnsAsync(new AuthResponse(true, "hash"));
        HttpClientServiceMock.Setup(x => x.PostAsync<UserSettingsResponse>(It.IsAny<string>(), It.IsAny<object>(), TestCancellationToken))
            .ReturnsAsync(new UserSettingsResponse(true, new NavixyUserSettings("UTC")));
        HttpClientServiceMock.Setup(x => x.PostAsync<TrackReadResponse>(It.IsAny<string>(), It.IsAny<object>(), TestCancellationToken))
            .Callback<string, object, CancellationToken>((_, parameters, _) => _sent.Add(JsonSerializer.Serialize(parameters)))
            .ReturnsAsync(() => pages[Math.Min(next++, pages.Length - 1)]);
        await PositionReader.Init(credential, TestCancellationToken);
        return [.. await PositionReader.GetPositionAsync(new DateTimeOffset(2026, 7, 17, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 7, 17, 6, 0, 0, TimeSpan.Zero), CreateDeviceTransporterVm(1, "Truck"), TestCancellationToken)];
    }

    [Test]
    public async Task History_IsNotSimplified()
    {
        await Read(new TrackReadResponse(true, false, [Point("2026-07-17 01:00:00", 4.7)]));

        Assert.That(_sent.Single(), Does.Contain("\"simplify\":false"));
    }

    [Test]
    public async Task ExceededPointLimit_ContinuesFromTheLastPoint_WithoutDuplicates()
    {
        var positions = await Read(
            new TrackReadResponse(true, true, [Point("2026-07-17 01:00:00", 4.70), Point("2026-07-17 01:00:10", 4.71), Point("2026-07-17 01:00:20", 4.72)]),
            new TrackReadResponse(true, false, [Point("2026-07-17 01:00:20", 4.72), Point("2026-07-17 01:00:30", 4.73)]));

        Assert.Multiple(() =>
        {
            Assert.That(_sent, Has.Count.EqualTo(2));
            Assert.That(_sent[1], Does.Contain("\"from\":\"2026-07-17 01:00:20\""));
            Assert.That(positions.Select(p => p.Latitude), Is.EqualTo(new[] { 4.70, 4.71, 4.72, 4.73 }));
        });
    }

    [Test]
    public void ExceededPointLimit_WithinOneSecond_FailsInsteadOfReturningATruncatedTrack()
        => Assert.That(() => Read(new TrackReadResponse(true, true, [Point("2026-07-17 01:00:00", 4.70), Point("2026-07-17 01:00:00", 4.71)])),
            Throws.InvalidOperationException);
}

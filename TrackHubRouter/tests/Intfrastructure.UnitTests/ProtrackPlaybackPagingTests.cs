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

using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Infrastructure.Protrack.Models;
using TrackHub.Router.Infrastructure.Tests;

namespace TrackHub.Router.Infrastructure.Protrack.Tests;

[TestFixture]
public class PlaybackPagingTests : PositionReaderTestsBase<PositionReader>
{
    private const long Base = 1_784_280_000;
    private readonly List<string> _urls = [];

    protected override PositionReader CreatePositionReader(ICredentialHttpClientFactory httpClientFactory, IHttpClientService httpClientService)
        => new(httpClientFactory, httpClientService, Mock.Of<ICredentialWriter>(), SessionStoreMock.Object);

    private void Pages(params PlaybackResponse[] pages)
    {
        _urls.Clear();
        var next = 0;
        HttpClientServiceMock.Setup(x => x.GetAsync<PlaybackResponse>(It.IsAny<string>(), It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
            .Callback((string url, IDictionary<string, string>? _, CancellationToken _) => _urls.Add(url))
            .ReturnsAsync(() => pages[Math.Min(next++, pages.Length - 1)]);
    }

    private static string Records(IEnumerable<(double Longitude, long Time)> records)
        => string.Join(';', records.Select(r => FormattableString.Invariant($"{r.Longitude},4.6,{r.Time},40,90")));

    private Task<IEnumerable<PositionVm>> Read()
        => PositionReader.GetPositionAsync(DateTimeOffset.FromUnixTimeSeconds(Base), DateTimeOffset.FromUnixTimeSeconds(Base + 7200), CreateDeviceTransporterVm(serial: "IMEI1"), TestCancellationToken);

    [Test]
    public async Task NextPage_StartsAtTheLastRecordSecond_AndSkipsTheRecordsAlreadyRead()
    {
        var first = Enumerable.Range(0, 998).Select(i => (-74.0 - i * 1e-4, Base + i)).Append((-75.0, Base + 998)).Append((-75.1, Base + 998));
        Pages(new PlaybackResponse(0, Records(first)), new PlaybackResponse(0, Records([(-75.0, Base + 998), (-75.1, Base + 998), (-75.2, Base + 998), (-75.3, Base + 999)])));

        var positions = (await Read()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(_urls[1], Does.Contain($"begintime={Base + 998}&"));
            Assert.That(positions, Has.Count.EqualTo(1002));
            Assert.That(positions.Select(p => (p.DeviceDateTime, p.Longitude)).Distinct().Count(), Is.EqualTo(1002));
        });
    }

    [Test]
    public void FullPageWithinOneSecond_FailsTheRead()
    {
        Pages(new PlaybackResponse(0, Records(Enumerable.Range(0, 1000).Select(i => (-74.0 - i * 1e-4, Base)))), new PlaybackResponse(0, null));

        Assert.That(Read, Throws.InvalidOperationException);
    }

    [Test]
    public void ErrorCodeInThePage_FailsTheRead()
    {
        Pages(new PlaybackResponse(10013, null));

        Assert.That(Read, Throws.InvalidOperationException.With.Message.Contains("10013"));
    }

    [Test]
    public async Task NoDataCode_IsAnEmptyHistory()
    {
        Pages(new PlaybackResponse(20023, null));

        Assert.That(await Read(), Is.Empty);
    }
}

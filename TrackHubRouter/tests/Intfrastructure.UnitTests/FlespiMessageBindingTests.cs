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

using TrackHub.Router.Domain.Records;
using TrackHub.Router.Infrastructure.Common.Helpers;
using TrackHub.Router.Infrastructure.Tests;

namespace TrackHub.Router.Infrastructure.Flespi.Tests;

[TestFixture]
public class MessageBindingTests
{
    [Test]
    public async Task HistoryMessages_BindTheDottedFlespiNames()
    {
        using var handler = new RecordingHttpHandler();
        handler.EnqueueJson("""
            {"result":[
              {"ident":"352625333222111","device.id":1201,"channel.id":55,"timestamp":1784280000.25,"position.latitude":4.710989,"position.longitude":-74.072092,
               "position.altitude":2641.0,"position.speed":48.3,"position.direction":310,"position.satellites":9,"engine.ignition.status":true,"vehicle.mileage":10234.5},
              {"ident":"352625333222111","timestamp":1784280120,"engine.ignition.status":false}
            ]}
            """);
        var factory = new Mock<ICredentialHttpClientFactory>();
        factory.Setup(f => f.CreateClientAsync(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(() => handler.CreateClient("https://flespi.io/"));
        var reader = new PositionReader(factory.Object, new HttpClientService());
        await reader.Init(new CredentialTokenDto(Guid.NewGuid(), "https://flespi.io/", "user", "pass", "flespi-token", null, null, null, null, null));
        var device = new DeviceTransporterVm(Guid.NewGuid(), 1201, "352625333222111", "Truck", "Truck", 1, "ABC123");

        var points = (await reader.GetPositionAsync(DateTimeOffset.FromUnixTimeSeconds(1784279000), DateTimeOffset.FromUnixTimeSeconds(1784290000), device, CancellationToken.None)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(points, Has.Count.EqualTo(1));
            Assert.That((points[0].Latitude, points[0].Speed, points[0].Attributes!.Value.Satellites), Is.EqualTo((4.710989, 48.3, (int?)9)));
            Assert.That(points[0].Attributes!.Value.Ignition, Is.True);
            Assert.That(points[0].Attributes!.Value.Mileage, Is.EqualTo(10_234_500d).Within(1e-6));
        });
    }
}

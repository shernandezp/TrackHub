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

using TrackHub.Router.Infrastructure.Tests;
using TrackHub.Router.Infrastructure.Wialon.Models;

namespace TrackHub.Router.Infrastructure.Wialon.Tests;

[TestFixture]
public class HistoryErrorTests : PositionReaderTestsBase<PositionReader>
{
    protected override PositionReader CreatePositionReader(ICredentialHttpClientFactory httpClientFactory, IHttpClientService httpClientService)
        => new(httpClientFactory, httpClientService, SessionStoreMock.Object);

    private void Answer(long error)
        => HttpClientServiceMock.Setup(x => x.PostAsync<MessageResponse>(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MessageResponse(null, 0, error));

    [Test]
    public async Task NoMessagesForTheInterval_IsAnEmptyHistory()
    {
        Answer(1001);

        var points = await PositionReader.GetPositionAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, CreateDeviceTransporterVm(), TestCancellationToken);

        Assert.That(points, Is.Empty);
    }

    [Test]
    public void AnyOtherError_StillFailsTheRead()
    {
        Answer(1004);

        Assert.That(() => PositionReader.GetPositionAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, CreateDeviceTransporterVm(), TestCancellationToken),
            Throws.InvalidOperationException);
    }
}

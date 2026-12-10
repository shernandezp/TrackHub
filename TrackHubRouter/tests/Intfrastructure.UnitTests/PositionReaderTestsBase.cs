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

namespace TrackHub.Router.Infrastructure.Tests;

public abstract class PositionReaderTestsBase<TPositionReader>
{
    protected Mock<ICredentialHttpClientFactory> HttpClientFactoryMock { get; private set; } = null!;
    protected Mock<IHttpClientService> HttpClientServiceMock { get; private set; } = null!;
    // Default mock: TryGet misses (out param stays default), so readers always log in.
    protected Mock<IProviderSessionStore> SessionStoreMock { get; private set; } = null!;
    protected TPositionReader PositionReader { get; private set; } = default!;
    protected CancellationToken TestCancellationToken { get; } = CancellationToken.None;

    protected abstract TPositionReader CreatePositionReader(
        ICredentialHttpClientFactory httpClientFactory,
        IHttpClientService httpClientService);

    [SetUp]
    public void BaseSetUp()
    {
        HttpClientFactoryMock = new Mock<ICredentialHttpClientFactory>();
        HttpClientServiceMock = new Mock<IHttpClientService>();
        SessionStoreMock = new Mock<IProviderSessionStore>();
        PositionReader = CreatePositionReader(HttpClientFactoryMock.Object, HttpClientServiceMock.Object);
    }

    protected DeviceTransporterVm CreateDeviceTransporterVm(
        int identifier = 1, 
        string name = "TestDevice",
        string serial = "",
        Guid? transporterId = null)
        => new()
        {
            TransporterId = transporterId ?? Guid.NewGuid(),
            Identifier = identifier,
            Name = name,
            DeviceName = name,
            Serial = serial,
            TransporterType = "Truck",
            TransporterTypeId = (short)TransporterType.Truck
        };

    protected List<DeviceTransporterVm> CreateDeviceTransporterVmList(params int[] identifiers)
        => identifiers.Select((id, index) => CreateDeviceTransporterVm(id, $"TestDevice{index + 1}")).ToList();

    protected void AssertIsEmpty<T>(IEnumerable<T> result)
    {
        Assert.That(result, Is.Empty);
    }

    protected void AssertIsNotEmpty<T>(IEnumerable<T> result)
    {
        Assert.That(result, Is.Not.Empty);
    }
}

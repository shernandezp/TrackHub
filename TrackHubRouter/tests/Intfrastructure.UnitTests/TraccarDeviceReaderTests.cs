// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using TrackHub.Router.Infrastructure.Traccar.Models;
using TrackHub.Router.Infrastructure.Tests;

namespace TrackHub.Router.Infrastructure.Traccar.Tests;

[TestFixture]
public class DeviceReaderTests : DeviceReaderTestsBase<DeviceReader>
{
    protected override DeviceReader CreateDeviceReader(
        ICredentialHttpClientFactory httpClientFactory,
        IHttpClientService httpClientService)
        => new(httpClientFactory, httpClientService);

    private static Device TraccarDevice(int id, string name, string uniqueId)
        => new(id, name, uniqueId, "online", false, null, 0, 0, "", "", "", "", new object());

    [Test]
    public async Task GetDeviceAsync_ReadsTheSingleDeviceFromTheArrayTraccarAnswers()
    {
        var deviceDto = CreateDeviceTransporterVm(1);
        HttpClientServiceMock.Setup(x => x.GetAsync<IEnumerable<Device>>("api/devices?id=1", null, TestCancellationToken))
            .ReturnsAsync([TraccarDevice(1, "Truck 1", "IMEI123")]);

        var result = await DeviceReader.GetDeviceAsync(deviceDto, TestCancellationToken);

        AssertEquals(result, CreateExpectedDeviceVm(1, "IMEI123", "Truck 1"));
    }

    [Test]
    public async Task GetDeviceAsync_AnEmptyArray_IsAnError()
    {
        HttpClientServiceMock.Setup(x => x.GetAsync<IEnumerable<Device>>("api/devices?id=1", null, TestCancellationToken))
            .ReturnsAsync([]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => DeviceReader.GetDeviceAsync(CreateDeviceTransporterVm(1), TestCancellationToken));
    }
}

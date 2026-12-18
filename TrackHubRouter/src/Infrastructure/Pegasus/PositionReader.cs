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

using TrackHub.Router.Domain.Extensions;
using TrackHub.Router.Domain.Helpers;
using TrackHub.Router.Domain.Interfaces;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Domain.Interfaces.Operator;
using TrackHub.Router.Infrastructure.Pegasus.Mappers;

namespace TrackHub.Router.Infrastructure.Pegasus;

public sealed class PositionReader(
    ICredentialHttpClientFactory httpClientFactory,
    IHttpClientService httpClientService,
    ICredentialWriter credentialWriter,
    IProviderSessionStore sessionStore)
    : PegasusReaderBase(httpClientFactory, httpClientService, credentialWriter, sessionStore), IPositionReader
{
    internal const int MaxEventsPerRequest = 200_000;
    private const string RawdataFields = "lat,lon,al,mph,head,sv,io_ign,dev_dist,dev_ign,temp,valid_position,code";

    public async Task<PositionVm> GetDevicePositionAsync(DeviceTransporterVm deviceDto, CancellationToken cancellationToken)
    {
        var vehicle = await GetAsync<VehicleLatest>($"vehicles/{deviceDto.Identifier}?select={LatestSelect}", cancellationToken);
        return vehicle?.Device is { Latest: { Loc: { Valid: not false } location } latest }
            ? latest.MapToPositionVm(location, deviceDto)
            : throw new InvalidOperationException($"Pegasus vehicle {deviceDto.Identifier} has no reported position.");
    }

    public async Task<IEnumerable<PositionVm>> GetDevicePositionAsync(IEnumerable<DeviceTransporterVm> devices, CancellationToken cancellationToken)
    {
        var devicesDictionary = devices.ToDeviceLookup(device => device.Serial);
        var vehicles = await GetAllVehiclesAsync<VehicleLatest>(LatestSelect, cancellationToken);
        return vehicles.MapToPositionVm(devicesDictionary).Distinct();
    }

    // Rawdata stops at 200,000 events per request, so a window that reaches the cap is halved and read again.
    // The halves share their boundary second; Distinct drops the overlap.
    public async Task<IEnumerable<PositionVm>> GetPositionAsync(DateTimeOffset from, DateTimeOffset to, DeviceTransporterVm deviceDto, CancellationToken cancellationToken)
    {
        var events = await WindowBisection.ReadAsync<RawEvent>(from, to, TimeSpan.FromSeconds(1), async (start, end) =>
        {
            var page = (await GetAsync<RawdataResponse>(
                $"rawdata?vehicles={deviceDto.Identifier}&from={PositionMapper.FormatUtc(start)}&to={PositionMapper.FormatUtc(end)}"
                + $"&fields={RawdataFields}&filter=valid_position",
                cancellationToken))?.Events ?? [];
            return page.Count < MaxEventsPerRequest ? page : null;
        });
        return events.MapToPositionVm(deviceDto)
            .Where(position => position.DeviceDateTime >= from && position.DeviceDateTime <= to)
            .Distinct();
    }
}

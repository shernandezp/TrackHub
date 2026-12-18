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

using TrackHub.Router.Infrastructure.Navixy.Mappers;
using TrackHub.Router.Domain.Interfaces;
using TrackHub.Router.Domain.Interfaces.Operator;
using TrackHub.Router.Domain.Extensions;
using TrackHub.Router.Domain.Helpers;

namespace TrackHub.Router.Infrastructure.Navixy;

public sealed class PositionReader(
    ICredentialHttpClientFactory httpClientFactory,
    IHttpClientService httpClientService,
    IProviderSessionStore sessionStore)
    : NavixyReaderBase(httpClientFactory, httpClientService, sessionStore), IPositionReader
{
    /// <summary>
    /// Uses tracker/list which includes last_update with current position.
    /// </summary>
    public async Task<PositionVm> GetDevicePositionAsync(DeviceTransporterVm deviceDto, CancellationToken cancellationToken)
    {
        var result = await PostNavixyAsync<TrackerListResponse>(
            "/v2/tracker/list", hash => new { hash }, cancellationToken);

        var tracker = result?.List?.FirstOrDefault(t => t.Tracker_id == deviceDto.Identifier);
        return tracker is null
            ? throw new InvalidOperationException($"Device not found: {deviceDto.Identifier}")
            : tracker.Value.MapToPositionVm(deviceDto, UserTimeZone);
    }

    public async Task<IEnumerable<PositionVm>> GetDevicePositionAsync(IEnumerable<DeviceTransporterVm> devices, CancellationToken cancellationToken)
    {
        var result = await PostNavixyAsync<TrackerListResponse>(
            "/v2/tracker/list", hash => new { hash }, cancellationToken);

        if (result?.List is null || !result.List.Any())
        {
            return [];
        }

        var devicesDictionary = devices.ToDeviceLookup(device => device.Identifier);
        return result.List
            .Where(t => devicesDictionary.ContainsKey((int)t.Tracker_id) && t.Last_update.HasValue)
            .MapToPositionVm(devicesDictionary, UserTimeZone)
            .Distinct();
    }

    /// <summary>
    /// Uses track/read endpoint to get historical position data.
    /// </summary>
    public async Task<IEnumerable<PositionVm>> GetPositionAsync(DateTimeOffset from, DateTimeOffset to, DeviceTransporterVm deviceDto, CancellationToken cancellationToken)
    {
        // Simplify defaults to true, and a track over the point limit comes back cut with limit_exceeded;
        // the rest is read from the last point's second.
        return await CursorPaging.ReadAsync(from, async start =>
        {
            var result = await PostNavixyAsync<TrackReadResponse>(
                "/v2/track/read",
                hash => new
                {
                    hash,
                    tracker_id = deviceDto.Identifier,
                    from = PositionMapper.FormatNavixyDate(start, UserTimeZone),
                    to = PositionMapper.FormatNavixyDate(to, UserTimeZone),
                    simplify = false
                },
                cancellationToken);
            IReadOnlyList<PositionVm> page = result?.List is null ? [] : [.. result.List.MapToPositionVm(deviceDto, UserTimeZone)];
            return (page, result is { Limit_exceeded: true });
        }, position => position.DeviceDateTime, position => position);
    }
}

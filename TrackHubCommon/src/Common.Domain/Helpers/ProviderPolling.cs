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

using Common.Domain.Enums;

namespace Common.Domain.Helpers;

// Shortest gap a provider's API allows between position polls of one account; zero means no limit.
// The Router paces its sync by it and Telemetry allows for it when deciding a unit is online.
public static class ProviderPolling
{
    public static int MinPositionIntervalSeconds(ProtocolType protocol) => protocol switch
    {
        ProtocolType.Flespi => 10,
        // showObjectReportExtern allows 6 requests a minute, shared with on-demand reads.
        ProtocolType.Webfleet => 15,
        // Mettax caps OpenAPI calls per account (code 63001) without publishing the quota.
        ProtocolType.Mettax => 60,
        // RedGPS requires 30 seconds between any two requests; 60 leaves a slot for device sync and health.
        ProtocolType.RedGps => 60,
        // Plaspy has no bulk position call and publishes no numeric limits, so every poll costs one request per device.
        ProtocolType.Plaspy => 120,
        // The standard plan allows 800 requests a day for the whole account, shared with health pings and device sync.
        ProtocolType.GpsTrackit => 300,
        _ => 0
    };
}

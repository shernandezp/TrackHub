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

namespace TrackHub.Telemetry.Domain.Helpers;

public static class OnlineWindow
{
    // Device clocks drift; a position further ahead than this comes from a wrong clock, not a fresh report.
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    public static DateTimeOffset? Until(
        DateTimeOffset lastPositionAt,
        bool ignitionOn,
        bool accBased,
        int onlineMinutes,
        int ignitionOnOnlineMinutes,
        TimeSpan floor,
        DateTimeOffset now)
    {
        if (lastPositionAt > now + MaxClockSkew)
        {
            return null;
        }

        var window = TimeSpan.FromMinutes(accBased && ignitionOn ? ignitionOnOnlineMinutes : onlineMinutes);
        return lastPositionAt + (window > floor ? window : floor);
    }

    // The Router polls at the slower of the account's interval and the provider's limit, and a fix taken
    // just after one poll is only read by the next one, so a unit reporting normally can look up to two
    // polling intervals old.
    public static TimeSpan Floor(int? accountIntervalSeconds, int providerMinIntervalSeconds)
        => accountIntervalSeconds is > 0
            ? TimeSpan.FromSeconds(2.0 * Math.Max(accountIntervalSeconds.Value, providerMinIntervalSeconds))
            : TimeSpan.Zero;
}

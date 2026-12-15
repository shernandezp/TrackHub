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

using Common.Infrastructure;

namespace TrackHub.Manager.Infrastructure.Entities;

public sealed class TransporterType(short transporterTypeId, bool accBased, double stoppedGap, double maxDistance, double maxTimeGap, int onlineMinutes, int ignitionOnOnlineMinutes) : BaseAuditableEntity
{

    public short TransporterTypeId { get; set; } = transporterTypeId;
    public bool AccBased { get; set; } = accBased;
    public double StoppedGap { get; set; } = stoppedGap;
    public double MaxDistance { get; set; } = maxDistance;
    public double MaxTimeGap { get; set; } = maxTimeGap;
    public int OnlineMinutes { get; set; } = onlineMinutes;
    public int IgnitionOnOnlineMinutes { get; set; } = ignitionOnOnlineMinutes;

}

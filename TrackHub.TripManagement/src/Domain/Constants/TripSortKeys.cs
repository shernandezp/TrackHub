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

namespace TrackHub.TripManagement.Domain.Constants;

/// <summary>The columns the dispatch board can be ordered by; anything else keeps the newest planned start first.</summary>
public static class TripSortKeys
{
    public const string PlannedStart = "plannedStart";
    public const string Code = "code";
    public const string Status = "status";
    public const string Customer = "customer";

    public static bool IsKnown(string? key) => key is PlannedStart or Code or Status or Customer;
}

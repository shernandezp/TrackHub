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

namespace TrackHub.TripManagement.Domain.Models;

public readonly record struct TimedCoordinateVm(double Latitude, double Longitude, double ElapsedSeconds);

public readonly record struct RouteLegPathVm(int Index, IReadOnlyCollection<TimedCoordinateVm> Points);

public readonly record struct RoadLegVm(int Index, double DistanceMeters, double DurationSeconds, IReadOnlyCollection<TimedCoordinateVm> Points);

public readonly record struct RouteProgressVm(double RemainingSeconds, double OffRouteMeters, int CorridorMeters);

public readonly record struct StopOrderSuggestionVm(
    IReadOnlyCollection<Guid> OrderedStopIds,
    int CurrentDurationSeconds,
    int SuggestedDurationSeconds,
    bool Improved,
    bool WindowsIgnored);

public readonly record struct RoutingCapabilitiesVm(string Provider, bool StopOrderSuggestion);

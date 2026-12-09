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

namespace TrackHub.Manager.Domain.Constants;

/// <summary>The resources a public link can open, each with the one scope its consumer checks.</summary>
public static class PublicLinkTargets
{
    public const string TripResourceType = "Trip";
    public const string TripTrackScope = "trip.track";

    private static readonly IReadOnlyDictionary<string, string> ScopeByResourceType = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [DocumentSharing.ResourceType] = DocumentSharing.ReadScope,
        [TripResourceType] = TripTrackScope,
    };

    public static bool IsKnown(string? resourceType)
        => resourceType is not null && ScopeByResourceType.ContainsKey(resourceType);

    public static string? ScopeFor(string? resourceType)
        => resourceType is not null && ScopeByResourceType.TryGetValue(resourceType, out var scope) ? scope : null;
}

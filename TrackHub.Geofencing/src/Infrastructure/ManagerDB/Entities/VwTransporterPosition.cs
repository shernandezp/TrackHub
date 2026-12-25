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

using NetTopologySuite.Geometries;

namespace TrackHub.Geofencing.Infrastructure.Entities;

public class VwTransporterPosition(
    Guid transporterId,
    string name,
    Point? geom,
    Guid accountId
    )
{

    public Guid TransporterId { get; set; } = transporterId;
    public string Name { get; set; } = name;
    public Point? Geom { get; set; } = geom;
    public Guid AccountId { get; set; } = accountId;

}


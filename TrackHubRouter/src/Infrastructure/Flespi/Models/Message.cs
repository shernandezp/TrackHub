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

using System.Text.Json.Serialization;

namespace TrackHub.Router.Infrastructure.Flespi.Models;

/// <summary>Timestamp is Unix seconds.</summary>
// Flespi parameters are dot-separated names and ident is a string.
internal readonly record struct Message(
    [property: JsonPropertyName("ident")] string? Ident,
    [property: JsonPropertyName("device.id")] long? Device_id,
    [property: JsonPropertyName("channel.id")] long? Channel_id,
    [property: JsonPropertyName("timestamp")] double? Timestamp,
    [property: JsonPropertyName("position.latitude")] double? Position_latitude,
    [property: JsonPropertyName("position.longitude")] double? Position_longitude,
    [property: JsonPropertyName("position.altitude")] double? Position_altitude,
    [property: JsonPropertyName("position.speed")] double? Position_speed,
    [property: JsonPropertyName("position.direction")] int? Position_direction,
    [property: JsonPropertyName("position.satellites")] int? Position_satellites,
    [property: JsonPropertyName("engine.ignition.status")] bool? Engine_ignition_status = null,
    [property: JsonPropertyName("vehicle.mileage")] double? Vehicle_mileage = null
);

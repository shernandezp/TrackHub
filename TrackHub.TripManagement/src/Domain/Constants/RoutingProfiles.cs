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

namespace TrackHub.TripManagement.Domain.Constants;

public static class RoutingProfiles
{
    public const string Car = "car";
    public const string Truck = "truck";
    public const string Bus = "bus";
    public const string Motorcycle = "motorcycle";
    public const string Default = Truck;

    public static string ForTransporterType(short typeId) => (TransporterType)typeId switch
    {
        TransporterType.Truck or TransporterType.Tractor or TransporterType.HeavyEquipment
            or TransporterType.ConstructionVehicle or TransporterType.CargoContainer => Truck,
        TransporterType.SchoolBus => Bus,
        TransporterType.Motorcycle or TransporterType.Scooter => Motorcycle,
        TransporterType.Car or TransporterType.Taxi or TransporterType.DeliveryVan or TransporterType.FleetVehicle => Car,
        _ => Default,
    };
}

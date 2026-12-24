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

namespace TrackHub.TripManagement.Application.UnitTests;

[TestFixture]
public class RoutingProfilesTests
{
    [TestCase(TransporterType.Truck, RoutingProfiles.Truck)]
    [TestCase(TransporterType.Tractor, RoutingProfiles.Truck)]
    [TestCase(TransporterType.HeavyEquipment, RoutingProfiles.Truck)]
    [TestCase(TransporterType.ConstructionVehicle, RoutingProfiles.Truck)]
    [TestCase(TransporterType.CargoContainer, RoutingProfiles.Truck)]
    [TestCase(TransporterType.SchoolBus, RoutingProfiles.Bus)]
    [TestCase(TransporterType.Motorcycle, RoutingProfiles.Motorcycle)]
    [TestCase(TransporterType.Scooter, RoutingProfiles.Motorcycle)]
    [TestCase(TransporterType.Car, RoutingProfiles.Car)]
    [TestCase(TransporterType.Taxi, RoutingProfiles.Car)]
    [TestCase(TransporterType.DeliveryVan, RoutingProfiles.Car)]
    [TestCase(TransporterType.FleetVehicle, RoutingProfiles.Car)]
    [TestCase(TransporterType.Boat, RoutingProfiles.Truck)]
    [TestCase(TransporterType.Person, RoutingProfiles.Truck)]
    public void A_transporter_type_routes_with_its_profile(TransporterType type, string profile)
        => Assert.That(RoutingProfiles.ForTransporterType((short)type), Is.EqualTo(profile));

    [Test]
    public void An_unknown_type_routes_with_the_default_profile()
        => Assert.That(RoutingProfiles.ForTransporterType(999), Is.EqualTo(RoutingProfiles.Default));
}

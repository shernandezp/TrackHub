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

using Common.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using TrackHub.Manager.Infrastructure.Interfaces;
using TrackHub.Manager.Domain.Interfaces;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.Entities;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;

namespace TrackHub.Manager.Infrastructure.UnitTests;

[TestFixture]
public class AlertResourceNameTests
{
    private Guid _accountId;
    private ApplicationDbContext _context = null!;

    [SetUp]
    public void SetUp()
    {
        _accountId = Guid.NewGuid();
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private async Task<string?> NameOf(string resourceType, string resourceId, string? payload)
    {
        await _context.AlertEvents.AddAsync(new AlertEvent(_accountId, "Any", "Warning", "Test", resourceType, resourceId, "Open", payload, $"k:{Guid.NewGuid():N}"));
        await _context.SaveChangesAsync();

        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.AccountId).Returns(_accountId);
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.User);
        principal.SetupGet(p => p.UserId).Returns(Guid.NewGuid());
        principal.SetupGet(p => p.Role).Returns("Administrator");
        var reader = new AlertEventReader(_context as IApplicationDbContext, principal.Object, Mock.Of<IVisibleTransporterReader>());

        return (await reader.GetAlertEventsAsync(_accountId, default, 0, 50, CancellationToken.None)).Items
            .Single(x => x.ResourceId == resourceId).ResourceName;
    }

    [Test]
    public async Task AStaffQualification_IsNamedByItsStaffMemberAndType_AlsoUnderTheLegacyResourceType()
    {
        var staff = new StaffMember(_accountId, "Ana Pérez", null, null, null, true, null, null, null, null);
        var qualification = new StaffQualification(_accountId, staff.StaffId, "MedicalCertificate", null, null, null, null, null, "Active", null, null);
        var legacy = new StaffQualification(_accountId, staff.StaffId, "DrivingLicense", null, null, null, null, null, "Active", null, null);
        await _context.StaffMembers.AddAsync(staff);
        await _context.StaffQualifications.AddRangeAsync(qualification, legacy);
        await _context.SaveChangesAsync();

        Assert.That(await NameOf("StaffQualification", qualification.StaffQualificationId.ToString(), null), Is.EqualTo("Ana Pérez · MedicalCertificate"));
        Assert.That(await NameOf("DriverQualification", legacy.StaffQualificationId.ToString(), null), Is.EqualTo("Ana Pérez · DrivingLicense"));
    }

    [Test]
    public async Task ADocument_IsNamedByItsTitle_ElseItsFileName()
    {
        Document Doc(string? title) => new(_accountId, "Transporter", "t", "User", "u", "Local", "k", "application/pdf", 1, "h", "Internal", "Active", null,
            "Account", "Clean", "soat.pdf", "Insurance", title);
        var titled = Doc("SOAT ABC123");
        var untitled = Doc(null);
        await _context.Documents.AddRangeAsync(titled, untitled);
        await _context.SaveChangesAsync();

        Assert.That(await NameOf("Document", titled.DocumentId.ToString(), """{"category":"Insurance"}"""), Is.EqualTo("SOAT ABC123"));
        Assert.That(await NameOf("Document", untitled.DocumentId.ToString(), null), Is.EqualTo("soat.pdf"));
    }

    [Test]
    public async Task ASynchronizedDevice_IsNamedByItsDevice_ElseItsSerial()
    {
        var operatorId = Guid.NewGuid();
        var device = new Device("Tracker ABC123", 13701, "487", 1, null, null, null, null, 0, operatorId, _accountId);
        await _context.Devices.AddAsync(device);
        await _context.SaveChangesAsync();

        Assert.That(await NameOf("SynchronizedDevice", device.DeviceId.ToString(), $$"""{"OperatorId":"{{operatorId}}","Identifier":13701,"Serial":"487"}"""), Is.EqualTo("Tracker ABC123"));
        Assert.That(await NameOf("SynchronizedDevice", "13701", $$"""{"OperatorId":"{{operatorId}}","Identifier":13701,"Serial":"487"}"""), Is.EqualTo("Tracker ABC123"));
        Assert.That(await NameOf("SynchronizedDevice", "99", $$"""{"OperatorId":"{{operatorId}}","Identifier":99,"Serial":"900"}"""), Is.EqualTo("900"));
    }

    [Test]
    public async Task OwnTables_WinOverThePayload_WhichStillNamesADeletedRecord()
    {
        var transporter = new Transporter("ABC123", 1, _accountId);
        await _context.Transporters.AddAsync(transporter);
        await _context.SaveChangesAsync();

        Assert.That(await NameOf("Transporter", transporter.TransporterId.ToString(), """{"Name":"OLD-NAME"}"""), Is.EqualTo("ABC123"));
        Assert.That(await NameOf("Transporter", Guid.NewGuid().ToString(), """{"Name":"GONE-1"}"""), Is.EqualTo("GONE-1"));
    }

    [TestCase("Trip", """{"tripCode":"TRP-1","transporterId":"x"}""", "TRP-1")]
    [TestCase("Geofence", """{"geofenceName":"Bodega Norte"}""", "Bodega Norte")]
    [TestCase("NotificationRule", """{"subject":"Cierre de vía","body":"x"}""", "Cierre de vía")]
    [TestCase("NotificationDelivery", """{"Channel":"Email","Attempts":5}""", "Email")]
    [TestCase("SmokeTest", null, null)]
    [TestCase("Message", "not json", null)]
    public async Task OtherResources_AreNamedFromTheirProducersPayload(string resourceType, string? payload, string? expected)
        => Assert.That(await NameOf(resourceType, Guid.NewGuid().ToString(), payload), Is.EqualTo(expected));
}

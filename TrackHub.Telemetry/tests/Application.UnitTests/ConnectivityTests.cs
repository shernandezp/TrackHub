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

using Common.Domain.Time;
using Common.Application.Interfaces;
using Common.Domain.Constants;
using Common.Domain.Enums;
using TrackHub.Telemetry.Domain.Enums;
using TrackHub.Telemetry.Domain.Helpers;
using TrackHub.Telemetry.Domain.Models;
using TrackHub.Telemetry.Infrastructure.TelemetryDB.Entities;
using TrackHub.Telemetry.Infrastructure.TelemetryDB.Readers;
using TransporterPositionEntity = TrackHub.Telemetry.Infrastructure.TelemetryDB.Entities.TransporterPosition;
using TransporterTypeEntity = TrackHub.Telemetry.Infrastructure.TelemetryDB.Entities.TransporterType;

namespace TrackHub.Telemetry.Application.UnitTests;

[TestFixture]
public class ConnectivityTests
{
    private static readonly DateTimeOffset LastFix = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = LastFix.AddMinutes(1);

    [Test]
    public void IgnitionOn_UsesTheIgnitionWindow_OnlyForIgnitionBasedTypes()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(OnlineWindow.Until(LastFix, true, true, 75, 5, TimeSpan.Zero, Now), Is.EqualTo(LastFix.AddMinutes(5)));
            Assert.That(OnlineWindow.Until(LastFix, false, true, 75, 5, TimeSpan.Zero, Now), Is.EqualTo(LastFix.AddMinutes(75)));
            Assert.That(OnlineWindow.Until(LastFix, true, false, 30, 5, TimeSpan.Zero, Now), Is.EqualTo(LastFix.AddMinutes(30)));
        }
    }

    [Test]
    public void PollingFloor_IsTwiceTheSlowerOfAccountIntervalAndProviderLimit()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(OnlineWindow.Floor(360, 0), Is.EqualTo(TimeSpan.FromMinutes(12)));
            Assert.That(OnlineWindow.Floor(60, 300), Is.EqualTo(TimeSpan.FromMinutes(10)));
            Assert.That(OnlineWindow.Floor(null, 300), Is.EqualTo(TimeSpan.Zero));
            Assert.That(OnlineWindow.Until(LastFix, true, true, 75, 5, OnlineWindow.Floor(360, 0), Now), Is.EqualTo(LastFix.AddMinutes(12)));
            Assert.That(OnlineWindow.Until(LastFix, false, true, 75, 5, OnlineWindow.Floor(360, 0), Now), Is.EqualTo(LastFix.AddMinutes(75)));
        }
    }

    [Test]
    public void FuturePosition_BeyondClockSkew_IsNotOnline()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(OnlineWindow.Until(Now.AddMinutes(4), false, false, 30, 30, TimeSpan.Zero, Now), Is.EqualTo(Now.AddMinutes(34)));
            Assert.That(OnlineWindow.Until(Now + DeviceClock.MaxAhead + TimeSpan.FromMinutes(1), false, false, 30, 30, TimeSpan.Zero, Now), Is.Null);
        }
    }

    private static (Infrastructure.TelemetryDB.ApplicationDbContext Context, Guid AccountId, Guid UserId, Guid Visible, Guid Silent) Seed()
    {
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var visible = Guid.NewGuid();
        var silent = Guid.NewGuid();
        var hidden = Guid.NewGuid();
        const long groupId = 3L;

        var context = TestDb.NewContext();
        context.TransporterTypes.Add(new TransporterTypeEntity { TransporterTypeId = 5, AccBased = true, OnlineMinutes = 75, IgnitionOnOnlineMinutes = 5 });
        context.Transporters.Add(new Transporter { TransporterId = visible, AccountId = accountId, Name = "ABC123", TransporterTypeId = 5 });
        context.Transporters.Add(new Transporter { TransporterId = silent, AccountId = accountId, Name = "DEF456", TransporterTypeId = 5 });
        context.Transporters.Add(new Transporter { TransporterId = hidden, AccountId = accountId, Name = "XYZ789", TransporterTypeId = 5 });
        context.Groups.Add(new Group { GroupId = groupId, AccountId = accountId, Active = true });
        context.Set<TransporterGroup>().AddRange(
            new TransporterGroup { TransporterId = visible, GroupId = groupId },
            new TransporterGroup { TransporterId = silent, GroupId = groupId });
        context.UsersGroup.Add(new UserGroup { UserId = userId, GroupId = groupId });
        context.Users.Add(new User { UserId = userId, AccountId = accountId });
        context.TransporterPositions.AddRange(
            new TransporterPositionEntity(visible, null, 4.6, -74.0, null, LastFix, 40, null, null, null, null, null, null, new AttributesVm(true, null, null, null, null)),
            new TransporterPositionEntity(hidden, null, 4.6, -74.0, null, LastFix, 0, null, null, null, null, null, null, null));
        context.SaveChanges();
        return (context, accountId, userId, visible, silent);
    }

    private static TransporterConnectivityReader Reader(Infrastructure.TelemetryDB.ApplicationDbContext context, Guid accountId, Guid userId)
    {
        var principal = TestDb.PrincipalFor(accountId, PrincipalType.User, userId, role: null);
        return new TransporterConnectivityReader(context, principal, new VisibleTransporterReader(context, principal));
    }

    private static void EnableGpsIntegration(Infrastructure.TelemetryDB.ApplicationDbContext context, Guid accountId, int storingIntervalSeconds)
    {
        context.AccountFeatures.Add(new AccountFeature
        {
            AccountFeatureId = Guid.NewGuid(),
            AccountId = accountId,
            FeatureKey = FeatureKeys.GpsIntegration,
            Enabled = true,
            ConfigurationJson = $$"""{"storingIntervalSeconds":{{storingIntervalSeconds}}}"""
        });
        context.SaveChanges();
    }

    [Test]
    public async Task Reader_ReturnsEveryVisibleUnit_WithItsTypeWindow()
    {
        var (context, accountId, userId, visible, silent) = Seed();

        var result = await Reader(context, accountId, userId).GetTransporterConnectivityAsync(userId, CancellationToken.None);

        Assert.That(result, Is.EquivalentTo(new[]
        {
            new TransporterConnectivityVm(visible, LastFix, LastFix.AddMinutes(5), false),
            new TransporterConnectivityVm(silent, null, null, false)
        }));
        await context.DisposeAsync();
    }

    [Test]
    public async Task Reader_GpsIntegrationAccount_AppliesThePollingFloor()
    {
        var (context, accountId, userId, visible, _) = Seed();
        EnableGpsIntegration(context, accountId, 300);

        var result = await Reader(context, accountId, userId).GetTransporterConnectivityAsync(userId, CancellationToken.None);

        var unit = result.Single(r => r.TransporterId == visible);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(unit.OnlineUntil, Is.EqualTo(LastFix.AddMinutes(10)));
            Assert.That(unit.BackgroundSync, Is.True);
        }
        await context.DisposeAsync();
    }

    [Test]
    public async Task Reader_SlowProvider_WidensTheFloorBeyondTheAccountInterval()
    {
        var (context, accountId, userId, visible, _) = Seed();
        EnableGpsIntegration(context, accountId, 60);
        var operatorId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        context.Operators.Add(new Operator { OperatorId = operatorId, AccountId = accountId, ProtocolType = (int)ProtocolType.GpsTrackit });
        context.Devices.Add(new Device { DeviceId = deviceId, OperatorId = operatorId, AccountId = accountId });
        context.TransporterDeviceAssignments.Add(new TransporterDeviceAssignment
        {
            TransporterDeviceAssignmentId = Guid.NewGuid(),
            AccountId = accountId,
            TransporterId = visible,
            DeviceId = deviceId,
            Status = (int)AssignmentStatus.Active,
            IsPrimary = true
        });
        context.SaveChanges();

        var result = await Reader(context, accountId, userId).GetTransporterConnectivityAsync(userId, CancellationToken.None);

        Assert.That(result.Single(r => r.TransporterId == visible).OnlineUntil, Is.EqualTo(LastFix.AddMinutes(10)));
        await context.DisposeAsync();
    }
}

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
using Moq;
using TrackHub.Manager.Domain.Constants;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.Interfaces;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class AssignableStaffTests
{
    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    private static StaffMemberReader Reader(ApplicationDbContext context, Guid accountId)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.AccountId).Returns(accountId);
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.User);
        return new StaffMemberReader(context as IApplicationDbContext, principal.Object);
    }

    private static StaffMember Staff(Guid accountId, string name, bool active = true, Guid? defaultTransporterId = null)
        => new(accountId, name, "+57300000000", "CC", "1", active, null, null, null, defaultTransporterId);

    private static StaffTransporterAssignment Assignment(Guid accountId, Guid staffId, Guid transporterId, string status, DateTimeOffset? endsAt = null)
        => new(accountId, staffId, transporterId, DateTimeOffset.UtcNow.AddDays(-1), endsAt, StaffAssignmentTypes.Regular, status, "test");

    [Test]
    public async Task OffersExactlyTheStaffTheAssignmentRuleAccepts_CurrentAssignmentFirst()
    {
        await using var context = NewContext(nameof(OffersExactlyTheStaffTheAssignmentRuleAccepts_CurrentAssignmentFirst));
        var accountId = Guid.NewGuid();
        var truck = new Transporter("truck", 1, accountId);
        var otherTruck = new Transporter("other", 1, accountId);
        var usual = Staff(accountId, "Ana Default", defaultTransporterId: truck.TransporterId);
        var today = Staff(accountId, "Zoe Assigned");
        var ended = Staff(accountId, "Eva Ended");
        var cancelled = Staff(accountId, "Carla Cancelled");
        var inactive = Staff(accountId, "Ines Inactive", active: false, defaultTransporterId: truck.TransporterId);
        var elsewhere = Staff(accountId, "Olga Elsewhere", defaultTransporterId: otherTruck.TransporterId);
        var unlinked = Staff(accountId, "Uma Unlinked");
        context.Transporters.AddRange(truck, otherTruck);
        context.StaffMembers.AddRange(usual, today, ended, cancelled, inactive, elsewhere, unlinked);
        context.StaffTransporterAssignments.AddRange(
            Assignment(accountId, today.StaffId, truck.TransporterId, StaffAssignmentStatuses.Active),
            Assignment(accountId, ended.StaffId, truck.TransporterId, StaffAssignmentStatuses.Active, DateTimeOffset.UtcNow.AddHours(-1)),
            Assignment(accountId, cancelled.StaffId, truck.TransporterId, StaffAssignmentStatuses.Cancelled));
        await context.SaveChangesAsync(CancellationToken.None);
        var reader = Reader(context, accountId);

        var offered = await reader.GetAssignableStaffAsync(accountId, truck.TransporterId, 50, CancellationToken.None);

        Assert.That(offered.Select(s => s.StaffId), Is.EqualTo(new[] { today.StaffId, usual.StaffId }));
        foreach (var staff in new[] { usual, today, ended, cancelled, inactive, elsewhere, unlinked })
        {
            var accepted = await reader.ValidateStaffAssignmentAsync(staff.StaffId, "Transporter", truck.TransporterId.ToString(), CancellationToken.None);
            Assert.That(offered.Any(s => s.StaffId == staff.StaffId), Is.EqualTo(accepted), staff.Name);
        }
    }

    [Test]
    public async Task AnotherAccountsUnit_OffersNobody()
    {
        await using var context = NewContext(nameof(AnotherAccountsUnit_OffersNobody));
        var accountId = Guid.NewGuid();
        var foreignTruck = new Transporter("foreign", 1, Guid.NewGuid());
        context.Transporters.Add(foreignTruck);
        context.StaffMembers.Add(Staff(accountId, "Ana Legacy", defaultTransporterId: foreignTruck.TransporterId));
        await context.SaveChangesAsync(CancellationToken.None);

        var offered = await Reader(context, accountId).GetAssignableStaffAsync(accountId, foreignTruck.TransporterId, 50, CancellationToken.None);

        Assert.That(offered, Is.Empty);
    }
}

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

using Common.Domain.Constants;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Application.UnitTests.Logins;

[TestFixture]
public class MembershipSelectorTests
{
    private static readonly DateTimeOffset Day = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly string[] SeededFromMostPrivileged = [Roles.Administrator, Roles.Manager, Roles.User, Roles.Audit];

    private static MembershipVm Membership(string? role, int createdAfterDays = 0, Guid? userId = null)
        => new(userId ?? Guid.NewGuid(), Guid.NewGuid(), role, role is null ? null : Array.IndexOf(SeededFromMostPrivileged, role) + 1, Guid.NewGuid(), Day.AddDays(createdAfterDays));

    [Test]
    public void TheRequestedAccountWins_WhenTheLoginCanUseIt()
    {
        var auditor = Membership(Roles.Audit);
        MembershipVm[] memberships = [Membership(Roles.Administrator), auditor];

        Assert.That(MembershipSelector.Select(memberships, auditor.AccountId), Is.SameAs(auditor));
    }

    [Test]
    public void AStaleRequestedAccountFallsBackToTheDefault()
    {
        var manager = Membership(Roles.Manager);
        MembershipVm[] memberships = [Membership(Roles.Audit), manager];

        Assert.That(MembershipSelector.Select(memberships, Guid.NewGuid()), Is.SameAs(manager));
    }

    [Test]
    public void TheDefaultIsTheMostPrivilegedMembership_ThenTheOldest_ThenById()
    {
        var administrator = Membership(Roles.Administrator, createdAfterDays: 9);
        var manager = Membership(Roles.Manager);
        var user = Membership(Roles.User);
        var olderAuditor = Membership(Roles.Audit, createdAfterDays: 1);
        var newerAuditor = Membership(Roles.Audit, createdAfterDays: 2);
        var noRole = Membership(null);

        Assert.Multiple(() =>
        {
            Assert.That(MembershipSelector.Select([noRole, newerAuditor, user, manager, administrator], null), Is.SameAs(administrator));
            Assert.That(MembershipSelector.Select([noRole, newerAuditor, user, manager], null), Is.SameAs(manager));
            Assert.That(MembershipSelector.Select([noRole, newerAuditor, user], null), Is.SameAs(user));
            Assert.That(MembershipSelector.Select([noRole, newerAuditor, olderAuditor], null), Is.SameAs(olderAuditor));
            Assert.That(MembershipSelector.Select([noRole], null), Is.SameAs(noRole));
        });
    }

    [Test]
    public void MembershipsOfTheSameRoleAndAge_AreOrderedById()
    {
        var first = Membership(Roles.Audit, userId: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var second = Membership(Roles.Audit, userId: Guid.Parse("00000000-0000-0000-0000-000000000002"));

        Assert.That(MembershipSelector.Select([second, first], null), Is.SameAs(first));
    }

    [Test]
    public void NoMembership_SelectsNothing()
        => Assert.That(MembershipSelector.Select([], Guid.NewGuid()), Is.Null);
}

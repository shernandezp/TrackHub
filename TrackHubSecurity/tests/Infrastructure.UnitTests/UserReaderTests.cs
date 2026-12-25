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

using static Infrastructure.UnitTests.SecurityStoreTests;
using Common.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Readers;

namespace Infrastructure.UnitTests;

// Pins the unpaged total, the tiebreaker for tied usernames, and account isolation. ILike has no
// in-memory implementation, so search forwarding is asserted at the handler level instead.
[TestFixture]
internal class UserReaderTests
{
    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    // A global service identity: account-transparent, so the paging assertions are undisturbed
    // by the reader's by-id account guard.
    private static ICurrentPrincipal ServicePrincipal()
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.ServiceClient);
        principal.SetupGet(p => p.AccountId).Returns((Guid?)null);
        return principal.Object;
    }

    [Test]
    public async Task GetUsersAsync_ReportsTheUnpagedTotalNotThePageLength()
    {
        var accountId = Guid.NewGuid();
        await using var context = NewContext(nameof(GetUsersAsync_ReportsTheUnpagedTotalNotThePageLength));

        await context.Users.AddRangeAsync(Enumerable.Range(0, 7).Select(i => NewUser(accountId, $"user-{i:00}")));
        await context.SaveChangesAsync(CancellationToken.None);

        var reader = new UserReader(context, ServicePrincipal());
        var page = await reader.GetUsersAsync(accountId, 0, 3, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Has.Count.EqualTo(3));
            Assert.That(page.TotalCount, Is.EqualTo(7));
        });
    }

    [Test]
    public async Task AUsername_IsUniqueWithinItsAccount_AndFreeInAnother()
    {
        var accountId = Guid.NewGuid();
        await using var context = NewContext(nameof(AUsername_IsUniqueWithinItsAccount_AndFreeInAnother));
        var ana = NewUser(accountId, "ana");
        var luis = NewUser(accountId, "luis");
        await context.Users.AddRangeAsync(ana, luis, NewUser(Guid.NewGuid(), "elsewhere"));
        await context.SaveChangesAsync(CancellationToken.None);
        var reader = new UserReader(context, ServicePrincipal());

        Assert.Multiple(async () =>
        {
            Assert.That(await reader.ValidateNewUsernameAsync(accountId, "ana", CancellationToken.None), Is.False);
            Assert.That(await reader.ValidateNewUsernameAsync(accountId, "elsewhere", CancellationToken.None), Is.True, "another account's username is free here");
            Assert.That(await reader.ValidateUsernameAsync(luis.UserId, "ana", CancellationToken.None), Is.False);
            Assert.That(await reader.ValidateUsernameAsync(luis.UserId, "elsewhere", CancellationToken.None), Is.True);
            Assert.That(await reader.ValidateUsernameAsync(ana.UserId, "ana", CancellationToken.None), Is.True, "a user keeps its own");
        });
    }

    [Test]
    public async Task AnEmailAddress_IsTakenOnceALoginHasIt_ExceptForThatLoginsOwnUser()
    {
        var accountId = Guid.NewGuid();
        await using var context = NewContext(nameof(AnEmailAddress_IsTakenOnceALoginHasIt_ExceptForThatLoginsOwnUser));
        var ana = NewUser(accountId, "ana");
        var luis = NewUser(accountId, "luis");
        await context.Users.AddRangeAsync(ana, luis);
        await context.SaveChangesAsync(CancellationToken.None);
        var reader = new UserReader(context, ServicePrincipal());

        Assert.Multiple(async () =>
        {
            Assert.That(await reader.ValidateEmailAddressAsync("ANA@mail.com", CancellationToken.None), Is.False);
            Assert.That(await reader.ValidateEmailAddressAsync("free@mail.com", CancellationToken.None), Is.True);
            Assert.That(await reader.ValidateEmailAddressAsync(ana.UserId, "ana@mail.com", CancellationToken.None), Is.True);
            Assert.That(await reader.ValidateEmailAddressAsync(luis.UserId, "ana@mail.com", CancellationToken.None), Is.False);
        });
    }

    [Test]
    public async Task GetUsersAsync_ScopesToTheAccount()
    {
        var accountId = Guid.NewGuid();
        var otherAccount = Guid.NewGuid();
        await using var context = NewContext(nameof(GetUsersAsync_ScopesToTheAccount));

        await context.Users.AddAsync(NewUser(accountId, "mine"));
        await context.Users.AddAsync(NewUser(otherAccount, "theirs"));
        await context.SaveChangesAsync(CancellationToken.None);

        var reader = new UserReader(context, ServicePrincipal());
        var page = await reader.GetUsersAsync(accountId, 0, 50, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(page.TotalCount, Is.EqualTo(1));
            Assert.That(page.Items.Single().Username, Is.EqualTo("mine"));
        });
    }

    [Test]
    public async Task GetUsersAsync_PagesTiedUsernamesWithoutLosingRows()
    {
        var accountId = Guid.NewGuid();
        await using var context = NewContext(nameof(GetUsersAsync_PagesTiedUsernamesWithoutLosingRows));

        var users = Enumerable.Range(0, 7).Select(_ => NewUser(accountId, "same")).ToList();
        await context.Users.AddRangeAsync(users);
        await context.SaveChangesAsync(CancellationToken.None);

        var reader = new UserReader(context, ServicePrincipal());
        var seen = new List<Guid>();
        for (var skip = 0; ; skip += 2)
        {
            var page = await reader.GetUsersAsync(accountId, skip, 2, null, CancellationToken.None);
            seen.AddRange(page.Items.Select(u => u.UserId));
            if (page.Items.Count == 0 || seen.Count >= page.TotalCount)
            {
                break;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.Unique, "a page boundary returned the same user twice");
            Assert.That(seen, Is.EquivalentTo(users.Select(u => u.UserId)), "paging lost or invented users");
        });
    }
}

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

using Ardalis.GuardClauses;
using Common.Application.Exceptions;
using Common.Domain.Constants;
using Common.Domain.Extensions;
using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Logins;
using TrackHub.Security.Domain.Models;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure.Entities;
using TrackHub.Security.Infrastructure.Readers;
using TrackHub.Security.Infrastructure.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class MembershipWriterTests : SecurityStoreTests
{
    private const string EmailAddress = "ana.lopez@mail.com";
    private const string Code = "12345678";

    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly Guid AccountB = Guid.NewGuid();
    private static readonly DateTimeOffset Tomorrow = DateTimeOffset.UtcNow.AddDays(1);

    private Guid _loginId;
    private Guid _inA;
    private Guid _pendingInB;

    [SetUp]
    public Task SeedRoles() => SeedRolesAsync();

    private MembershipWriter Writer(Guid accountId) => new(NewContext(), ManagerOf(accountId));

    private MembershipReader Reader() => new(NewContext());

    private static NewMembershipDto NewMembership(Guid accountId, int roleId = AuditRoleId)
        => new(accountId, EmailAddress, "ana.lopez", "Ana", "Lopez", roleId);

    private static AccessCodeDto Stored(string code) => new(OneTimeCode.Hash(code), Tomorrow);

    private async Task SeedPendingAsync()
    {
        var login = new Login(EmailAddress, "hash", resetRequired: false);
        var inA = Membership(login, AccountA);
        var pendingInB = Membership(login, AccountB);
        pendingInB.IssueAccessCode(OneTimeCode.Hash(Code), Tomorrow);
        await SeedAsync(inA, pendingInB);
        (_loginId, _inA, _pendingInB) = (login.LoginId, inA.UserId, pendingInB.UserId);
    }

    private async Task<Guid> SeedStrangerAsync()
    {
        var stranger = Membership(new Login("stranger@mail.com", "hash", false), AccountA, "stranger");
        await SeedAsync(stranger);
        return stranger.UserId;
    }

    [Test]
    public async Task CreateWithLoginAsync_CreatesALoginThatMustReplaceItsPassword_AndTheRole()
    {
        var userId = await Writer(AccountA).CreateWithLoginAsync(NewMembership(AccountA), "Temp-Passw0rd", CancellationToken.None);

        var user = await UserAsync(userId);
        Assert.Multiple(() =>
        {
            Assert.That(user.Username, Is.EqualTo("ana.lopez"));
            Assert.That(user.LinkPending, Is.False);
            Assert.That(user.Login.ResetRequired, Is.True);
            Assert.That(user.Login.Password.VerifyHashedPassword("Temp-Passw0rd"), Is.True);
            Assert.That(user.Roles.Select(r => r.RoleId), Is.EqualTo(new[] { AuditRoleId }));
        });
    }

    [Test]
    public async Task CreateWithLoginAsync_RefusesARoleAboveTheCallersOwn()
        => await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Writer(AccountA).CreateWithLoginAsync(NewMembership(AccountA, roleId: 1), "Temp-Passw0rd", CancellationToken.None));

    [Test]
    public async Task CreatePendingAsync_AttachesAMembershipThatGrantsNothingUntilItsCodeIsRedeemed()
    {
        var login = new Login(EmailAddress, "hash", resetRequired: false);
        await SeedAsync(Membership(login, AccountA));

        var userId = await Writer(AccountB).CreatePendingAsync(NewMembership(AccountB), login.LoginId, Stored(Code), CancellationToken.None);

        var pending = await UserAsync(userId);
        Assert.Multiple(() =>
        {
            Assert.That(pending.LoginId, Is.EqualTo(login.LoginId));
            Assert.That(pending.LinkPending, Is.True);
            Assert.That(pending.LinkCodeHash, Is.EqualTo(OneTimeCode.Hash(Code)));
            Assert.That(pending.LinkCodeExpiresAt, Is.EqualTo(Tomorrow));
            Assert.That(NewContext().Logins.Count(), Is.EqualTo(1));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task LinkingALoginThatOpensNothing_ReplacesThePasswordAnotherAdministratorMayKnow(bool alreadyInvited)
    {
        const string Temporary = "Temp-Passw0rd";
        var login = new Login(EmailAddress, "known-by-A".HashPassword(), resetRequired: false);
        var inA = Membership(login, AccountA, active: false);
        var invited = Membership(login, AccountB);
        invited.IssueAccessCode(OneTimeCode.Hash(Code), Tomorrow);
        await SeedAsync(alreadyInvited ? [inA, invited] : [inA]);

        var userId = invited.UserId;
        if (alreadyInvited)
        {
            await Writer(AccountB).LinkAsync(userId, Temporary, CancellationToken.None);
        }
        else
        {
            userId = await Writer(AccountB).CreateLinkedAsync(NewMembership(AccountB), login.LoginId, Temporary, CancellationToken.None);
        }

        var stored = NewContext().Logins.Single();
        var linked = await UserAsync(userId);
        var former = await UserAsync(inA.UserId);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Password.VerifyHashedPassword("known-by-A"), Is.False);
            Assert.That(stored.Password.VerifyHashedPassword(Temporary), Is.True);
            Assert.That(stored.ResetRequired, Is.True);
            Assert.That(linked.LinkPending, Is.False);
            Assert.That(former.LinkPending, Is.True, "the former account hands over a code before it is open again");
        });
    }

    [Test]
    public async Task IssueAccessCodeAsync_ReplacesTheStoredCode()
    {
        await SeedPendingAsync();

        await Writer(AccountB).IssueAccessCodeAsync(_pendingInB, Stored("87654321"), CancellationToken.None);

        Assert.That((await UserAsync(_pendingInB)).LinkCodeHash, Is.EqualTo(OneTimeCode.Hash("87654321")));
    }

    [Test]
    public async Task IssueAccessCodeAsync_ForAnotherAccountsMembership_IsNotFound()
    {
        await SeedPendingAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => Writer(AccountA).IssueAccessCodeAsync(_pendingInB, Stored(Code), CancellationToken.None));
    }

    [Test]
    public async Task RedeemAccessCodeAsync_MakesTheMembershipUsable_AndClearsItsCode()
    {
        await SeedPendingAsync();

        await Writer(AccountA).RedeemAccessCodeAsync(_inA, _pendingInB, CancellationToken.None);

        var membership = await UserAsync(_pendingInB);
        Assert.Multiple(() =>
        {
            Assert.That(membership.LinkPending, Is.False);
            Assert.That(membership.LinkCodeHash, Is.Null);
            Assert.That(membership.LinkCodeExpiresAt, Is.Null);
        });
    }

    [Test]
    public async Task RedeemAccessCodeAsync_AMembershipOfAnotherLogin_IsNotFound()
    {
        await SeedPendingAsync();
        var stranger = await SeedStrangerAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => Writer(AccountA).RedeemAccessCodeAsync(stranger, _pendingInB, CancellationToken.None));

        Assert.That((await UserAsync(_pendingInB)).LinkPending, Is.True);
    }

    [Test]
    public async Task RecordAccessCodeFailureAsync_Counts_AndTheFifthBurnsTheCode()
    {
        await SeedPendingAsync();

        for (var attempt = 1; attempt < AccessCodePolicy.MaxFailedAttempts; attempt++)
        {
            await Writer(AccountA).RecordAccessCodeFailureAsync(_inA, CancellationToken.None);
            Assert.That((await UserAsync(_pendingInB)).LinkCodeFailedAttempts, Is.EqualTo(attempt));
        }

        await Writer(AccountA).RecordAccessCodeFailureAsync(_inA, CancellationToken.None);

        var burned = await UserAsync(_pendingInB);
        Assert.Multiple(async () =>
        {
            Assert.That(burned.LinkCodeHash, Is.Null, "a burned code is gone: the administrator issues a new one");
            Assert.That(burned.LinkPending, Is.True);
            Assert.That(await Reader().GetPendingAccessCodesAsync(_inA, CancellationToken.None), Is.Empty);
        });
    }

    [Test]
    public async Task RecordAccessCodeFailureAsync_AStrangersGuessesDoNotBurnSomeoneElsesCode()
    {
        await SeedPendingAsync();

        await Writer(AccountA).RecordAccessCodeFailureAsync(await SeedStrangerAsync(), CancellationToken.None);

        Assert.That((await UserAsync(_pendingInB)).LinkCodeFailedAttempts, Is.Zero);
    }

    [Test]
    public async Task EnsureRoleAsync_AddsAMissingRole_Once()
    {
        await SeedPendingAsync();

        await Writer(AccountA).EnsureRoleAsync(_inA, AuditRoleId, CancellationToken.None);
        await Writer(AccountA).EnsureRoleAsync(_inA, AuditRoleId, CancellationToken.None);

        Assert.That(NewContext().UserRoles.Count(ur => ur.UserId == _inA && ur.RoleId == AuditRoleId), Is.EqualTo(1));
    }

    [Test]
    public async Task Reader_ListsTheUsableMembershipsOfTheCallersLogin_TheCallersFirst()
    {
        var login = new Login(EmailAddress, "hash", false);
        var inA = Membership(login, AccountA);
        var pending = Membership(login, AccountB);
        pending.IssueAccessCode(OneTimeCode.Hash(Code), Tomorrow);
        var inC = Membership(login, Guid.NewGuid());
        await SeedAsync(
            inA,
            pending,
            inC,
            Membership(login, Guid.NewGuid(), active: false),
            Membership(new Login("stranger@mail.com", "hash", false), AccountA, "stranger"),
            new UserRole { UserId = inC.UserId, RoleId = AuditRoleId },
            new UserRole { UserId = inC.UserId, RoleId = UserRoleId });

        var memberships = await Reader().GetUsableOfSameLoginAsync(inC.UserId, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(memberships.Select(m => m.UserId), Is.EqualTo(new[] { inC.UserId, inA.UserId }));
            Assert.That(memberships.First().Role, Is.EqualTo(Roles.User), "the most privileged role names the membership");
        });
    }

    [Test]
    public async Task Reader_Find_TellsTheCasesApart()
    {
        await SeedPendingAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(await Reader().FindAsync(AccountA, "nobody@mail.com", CancellationToken.None), Is.EqualTo(default(MembershipLookupVm)));
            Assert.That(await Reader().FindAsync(Guid.NewGuid(), " Ana.Lopez@Mail.com ", CancellationToken.None), Is.EqualTo(new MembershipLookupVm(_loginId, null, false)));
            Assert.That(await Reader().FindAsync(AccountA, EmailAddress, CancellationToken.None), Is.EqualTo(new MembershipLookupVm(_loginId, _inA, false)));
            Assert.That(await Reader().FindAsync(AccountB, EmailAddress, CancellationToken.None), Is.EqualTo(new MembershipLookupVm(_loginId, _pendingInB, true)));
        });
    }

    [Test]
    public async Task Reader_PendingAccessCodes_AreThoseOfTheCallersLoginOnly()
    {
        await SeedPendingAsync();
        var stranger = await SeedStrangerAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(
                await Reader().GetPendingAccessCodesAsync(_inA, CancellationToken.None),
                Is.EqualTo(new[] { new PendingAccessCodeVm(_pendingInB, AccountB, OneTimeCode.Hash(Code), Tomorrow) }));
            Assert.That(await Reader().GetPendingAccessCodesAsync(stranger, CancellationToken.None), Is.Empty);
        });
    }

    [Test]
    public async Task Reader_UsernamesStartingWith_AreThoseOfTheAccount()
    {
        await SeedPendingAsync();
        await SeedStrangerAsync();

        Assert.That(await Reader().GetUsernamesStartingWithAsync(AccountA, "ana", CancellationToken.None), Is.EqualTo(new[] { "ana.lopez" }));
    }

    [Test]
    public async Task Reader_ALoginIsShared_WhenAnotherAccountHoldsItToo()
    {
        await SeedPendingAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(await Reader().IsLoginSharedAsync(_inA, CancellationToken.None), Is.True);
            Assert.That(await Reader().IsLoginSharedAsync(await SeedStrangerAsync(), CancellationToken.None), Is.False);
        });
    }
}

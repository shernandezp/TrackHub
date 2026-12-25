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

using Common.Application.Exceptions;
using Common.Domain.Extensions;
using Microsoft.EntityFrameworkCore;
using TrackHub.Security.Domain.Logins;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure.Entities;
using TrackHub.Security.Infrastructure.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class UserWriterTests : SecurityStoreTests
{
    private const string CurrentPassword = "Current-Passw0rd";
    private const string NewPassword = "New-Passw0rd";

    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly Guid AccountB = Guid.NewGuid();

    private Guid _loginId;
    private Guid _inA;
    private Guid _inB;

    private UserWriter Writer() => new(NewContext(), GlobalService());

    private async Task SeedSharedLoginAsync(Action<Login, User, User>? arrange = null)
    {
        var login = new Login("shared@mail.com", CurrentPassword.HashPassword(), resetRequired: false);
        var inA = Membership(login, AccountA, "shared");
        var inB = Membership(login, AccountB, "shared");
        arrange?.Invoke(login, inA, inB);
        await SeedAsync(inA, inB);
        (_loginId, _inA, _inB) = (login.LoginId, inA.UserId, inB.UserId);
    }

    private static UpdateUserDto UpdateDtoFor(User user, string emailAddress, bool active = true)
        => new(user.UserId, user.Username, emailAddress, user.FirstName, user.SecondName, user.LastName, user.SecondSurname, user.DOB, active, false);

    [Test]
    public async Task CreateUserAsync_CreatesALoginThatMustReplaceItsPassword()
    {
        var created = await Writer().CreateUserAsync(
            new CreateUserDto { Username = "ana", Password = NewPassword, EmailAddress = " Ana.Lopez@Example.COM ", FirstName = "Ana", LastName = "Lopez", Active = true },
            AccountA,
            CancellationToken.None);

        var user = await UserAsync(created.UserId);
        Assert.Multiple(() =>
        {
            Assert.That(user.Login.EmailAddress, Is.EqualTo("ana.lopez@example.com"), "sign-in and uniqueness compare the normalized address");
            Assert.That(user.Login.ResetRequired, Is.True);
            Assert.That(user.Login.Password.VerifyHashedPassword(NewPassword), Is.True);
            Assert.That(user.LinkPending, Is.False);
        });
    }

    [Test]
    public async Task ChangeOwnPasswordAsync_ReStampsTheLoginAndEveryMembership_AndChangesNothingElse()
    {
        await SeedSharedLoginAsync();
        var before = await LoginAsync(_loginId);

        await Writer().ChangeOwnPasswordAsync(new UserPasswordDto(_inA, NewPassword, CurrentPassword), CancellationToken.None);

        var after = await LoginAsync(_loginId);
        Assert.Multiple(() =>
        {
            Assert.That(after.Password.VerifyHashedPassword(NewPassword), Is.True);
            Assert.That(after.SecurityStamp, Is.Not.EqualTo(before.SecurityStamp));
            Assert.That(after.Memberships.Select(m => m.SecurityStamp).Intersect(before.Memberships.Select(m => m.SecurityStamp)), Is.Empty);
            Assert.That(after.ResetRequired, Is.False);
            Assert.That(after.Memberships.Any(m => m.LinkPending), Is.False);
        });
    }

    [Test]
    public async Task ChangeOwnPasswordAsync_WrongCurrentPassword_IsRefused()
    {
        await SeedSharedLoginAsync();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Writer().ChangeOwnPasswordAsync(
            new UserPasswordDto(_inA, NewPassword, "not-the-password"), CancellationToken.None));

        Assert.That((await LoginAsync(_loginId)).Password.VerifyHashedPassword(CurrentPassword), Is.True);
    }

    [Test]
    public async Task ResetPasswordAsync_PausesEveryOtherAccount()
    {
        await SeedSharedLoginAsync((login, inA, inB) =>
        {
            login.LoginAttempts = 4;
            login.LockedUntil = DateTimeOffset.UtcNow.AddMinutes(10);
            inB.LinkCodeHash = OneTimeCode.Hash("22222222");
        });
        var before = await LoginAsync(_loginId);

        await Writer().ResetPasswordAsync(new UserPasswordDto(_inA, NewPassword), CancellationToken.None);

        var after = await LoginAsync(_loginId);
        var inA = after.Memberships.Single(m => m.UserId == _inA);
        var inB = after.Memberships.Single(m => m.UserId == _inB);
        Assert.Multiple(() =>
        {
            Assert.That(after.ResetRequired, Is.True);
            Assert.That(after.LoginAttempts, Is.Zero);
            Assert.That(after.LockedUntil, Is.Null);
            Assert.That(inA.LinkPending, Is.False);
            Assert.That(inB.LinkPending, Is.True, "a password an administrator knows must not open another account");
            Assert.That(inB.LinkCodeHash, Is.Null);
            Assert.That(after.SecurityStamp, Is.Not.EqualTo(before.SecurityStamp));
            Assert.That(after.Memberships.Select(m => m.SecurityStamp).Intersect(before.Memberships.Select(m => m.SecurityStamp)), Is.Empty);
        });
    }

    [Test]
    public async Task ResetPasswordAsync_NeverOpensAMembershipThatWaitsForItsCode()
    {
        var code = OneTimeCode.Hash("11111111");
        await SeedSharedLoginAsync((_, inA, _) => inA.IssueAccessCode(code, DateTimeOffset.UtcNow.AddDays(1)));

        await Writer().ResetPasswordAsync(new UserPasswordDto(_inA, NewPassword), CancellationToken.None);

        var waiting = await UserAsync(_inA);
        Assert.Multiple(() =>
        {
            Assert.That(waiting.LinkPending, Is.True);
            Assert.That(waiting.LinkCodeHash, Is.EqualTo(code));
        });
    }

    [Test]
    public async Task UpdateUserAsync_ReStampsOnlyWhenTheUserIsDeactivated()
    {
        await SeedSharedLoginAsync();
        var seeded = await UserAsync(_inA);

        await Writer().UpdateUserAsync(UpdateDtoFor(seeded, seeded.Login.EmailAddress), CancellationToken.None);
        Assert.That((await UserAsync(_inA)).SecurityStamp, Is.EqualTo(seeded.SecurityStamp), "a profile edit that keeps the user active must not end their sessions");

        await Writer().UpdateUserAsync(UpdateDtoFor(seeded, seeded.Login.EmailAddress, active: false), CancellationToken.None);
        var deactivated = await UserAsync(_inA);
        Assert.Multiple(() =>
        {
            Assert.That(deactivated.Active, Is.False);
            Assert.That(deactivated.SecurityStamp, Is.Not.EqualTo(seeded.SecurityStamp), "deactivation must end the user's sessions");
        });
    }

    [Test]
    public async Task UpdateUserAsync_ChangesTheAddressOfALoginThatBelongsToOneAccount()
    {
        var login = new Login("old@mail.com", CurrentPassword.HashPassword(), resetRequired: false);
        var user = Membership(login, AccountA, "solo");
        await SeedAsync(user);

        await Writer().UpdateUserAsync(UpdateDtoFor(user, "New@Mail.com") with { Username = "renamed" }, CancellationToken.None);

        var updated = await UserAsync(user.UserId);
        Assert.Multiple(() =>
        {
            Assert.That(updated.Login.EmailAddress, Is.EqualTo("new@mail.com"));
            Assert.That(updated.Username, Is.EqualTo("renamed"));
        });
    }

    [Test]
    public async Task UnlockUserAsync_ClearsTheLockoutOnTheLogin()
    {
        await SeedSharedLoginAsync((login, _, _) =>
        {
            login.LoginAttempts = 5;
            login.LockedUntil = DateTimeOffset.UtcNow.AddMinutes(10);
        });

        await Writer().UnlockUserAsync(_inA, CancellationToken.None);

        var login = await LoginAsync(_loginId);
        Assert.Multiple(() =>
        {
            Assert.That(login.LoginAttempts, Is.Zero);
            Assert.That(login.LockedUntil, Is.Null);
        });
    }

    [Test]
    public async Task DeleteUserAsync_KeepsTheLoginWhileAnotherAccountUsesIt_AndRemovesItWithItsLastMembership()
    {
        await SeedSharedLoginAsync();

        await Writer().DeleteUserAsync(_inA, CancellationToken.None);
        var check = NewContext();
        Assert.Multiple(() =>
        {
            Assert.That(check.Users.Select(u => u.UserId).ToList(), Is.EqualTo(new[] { _inB }));
            Assert.That(check.Logins.Count(), Is.EqualTo(1));
        });

        await Writer().DeleteUserAsync(_inB, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(check.Users.Any(), Is.False);
            Assert.That(check.Logins.Any(), Is.False);
        });
    }
}

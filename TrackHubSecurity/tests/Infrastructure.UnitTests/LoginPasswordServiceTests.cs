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

using Common.Domain.Extensions;
using Common.Domain.Logins;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrackHub.Security.Application.Logins;
using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Interfaces;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Entities;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class LoginPasswordServiceTests : SecurityStoreTests
{
    private const string EmailAddress = "ana@mail.com";
    private const string Temporary = "Temp-Passw0rd";
    private const string Chosen = "Chosen-Passw0rd";

    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly Guid AccountB = Guid.NewGuid();

    private Mock<IOutboxSignal> _signal = null!;
    private Guid _loginId;
    private Guid _inA;
    private Guid _pendingInB;

    [SetUp]
    public void Setup() => _signal = new Mock<IOutboxSignal>();

    private async Task SeedLoginAsync(bool resetRequired = true, int loginAttempts = 0)
    {
        var login = new Login(EmailAddress, Temporary.HashPassword(), resetRequired) { LoginAttempts = loginAttempts };
        var inA = Membership(login, AccountA);
        var pendingInB = Membership(login, AccountB);
        pendingInB.LinkPending = true;
        await SeedAsync(inA, pendingInB);
        (_loginId, _inA, _pendingInB) = (login.LoginId, inA.UserId, pendingInB.UserId);
    }

    private Task<bool> ReplaceAsync(string emailAddress = EmailAddress, string current = Temporary)
        => new LoginPasswordService(new LoginPasswordStore(NewContext(), _signal.Object)).ReplaceTemporaryPasswordAsync(emailAddress, current, Chosen, CancellationToken.None);

    [Test]
    public async Task TheRightTemporaryPassword_IsReplaced_AndEverySessionEnds()
    {
        await SeedLoginAsync(loginAttempts: 2);
        var before = await LoginAsync(_loginId);

        var replaced = await ReplaceAsync(" Ana@Mail.com ");

        var after = await LoginAsync(_loginId);
        Assert.Multiple(() =>
        {
            Assert.That(replaced, Is.True);
            Assert.That(after.Password.VerifyHashedPassword(Chosen), Is.True);
            Assert.That(after.ResetRequired, Is.False);
            Assert.That(after.LoginAttempts, Is.Zero);
            Assert.That(after.SecurityStamp, Is.Not.EqualTo(before.SecurityStamp));
            Assert.That(after.Memberships.Select(m => m.SecurityStamp).Intersect(before.Memberships.Select(m => m.SecurityStamp)), Is.Empty);
            Assert.That(after.Memberships.Single(m => m.UserId == _pendingInB).LinkPending, Is.True, "choosing a password never opens an account that waits for its access code");
        });
    }

    [Test]
    public async Task Success_IsAuditedOnEachMembershipsAccount_WithThatMembershipAsActor()
    {
        await SeedLoginAsync();

        await ReplaceAsync();

        var recorded = (await NewContext().OutboxMessages.Where(message => message.MessageType == OutboxMessageTypes.AuditEvent).ToListAsync())
            .Select(message => JsonSerializer.Deserialize<SecurityAuditEventDto>(message.PayloadJson)!)
            .Select(audit => (audit.AccountId, audit.ActorId, audit.Action));
        Assert.That(recorded, Is.EquivalentTo(new[]
        {
            ((Guid?)AccountA, _inA.ToString(), "UserPasswordChanged"),
            ((Guid?)AccountB, _pendingInB.ToString(), "UserPasswordChanged"),
        }));
        _signal.Verify(s => s.MessageEnqueued(), Times.Once);
    }

    [Test]
    public async Task AWrongPassword_IsRefused_AndCountsOnTheSameLockoutAsSignIn()
    {
        await SeedLoginAsync();

        for (var attempt = 1; attempt <= LoginLockout.MaximumFailedAttempts; attempt++)
        {
            Assert.That(await ReplaceAsync(current: "not-the-password"), Is.False);
            Assert.That((await LoginAsync(_loginId)).LoginAttempts, Is.EqualTo(attempt));
        }

        var locked = await LoginAsync(_loginId);
        Assert.Multiple(async () =>
        {
            Assert.That(locked.LockedUntil, Is.GreaterThan(DateTimeOffset.UtcNow));
            Assert.That(await ReplaceAsync(), Is.False, "a locked login refuses the right password too");
            Assert.That((await LoginAsync(_loginId)).Password.VerifyHashedPassword(Temporary), Is.True);
        });
    }

    [Test]
    public async Task FailuresThatOverlap_AreAllCounted()
    {
        await SeedLoginAsync();
        await using var first = NewContext();
        await using var second = NewContext();
        await first.Logins.AsTracking().FirstAsync();
        await second.Logins.AsTracking().FirstAsync();

        await new LoginPasswordStore(first, _signal.Object).RecordFailureAsync(_loginId, DateTimeOffset.UtcNow, CancellationToken.None);
        await new LoginPasswordStore(second, _signal.Object).RecordFailureAsync(_loginId, DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.That((await LoginAsync(_loginId)).LoginAttempts, Is.EqualTo(2));
    }

    [Test]
    public async Task AnUnknownAddress_IsRefused()
    {
        await SeedLoginAsync();

        Assert.That(await ReplaceAsync("nobody@mail.com"), Is.False);
    }

    [Test]
    public async Task ALoginThatDoesNotOweAChange_IsRefused_AndKeepsItsPassword()
    {
        await SeedLoginAsync(resetRequired: false);

        Assert.Multiple(async () =>
        {
            Assert.That(await ReplaceAsync(), Is.False);
            Assert.That((await LoginAsync(_loginId)).Password.VerifyHashedPassword(Temporary), Is.True);
        });
        Assert.That(await NewContext().OutboxMessages.AnyAsync(), Is.False);
    }
}

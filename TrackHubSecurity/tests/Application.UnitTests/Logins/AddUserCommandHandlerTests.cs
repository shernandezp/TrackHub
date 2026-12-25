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
using Common.Domain.Constants;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Application.Logins;
using TrackHub.Security.Application.Logins.Commands;
using TrackHub.Security.Application.Users.Events;
using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Logins;

namespace Application.UnitTests.Logins;

[TestFixture]
public class AddUserCommandHandlerTests
{
    private const string EmailAddress = "ana@mail.com";
    private const int RoleId = 5;

    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid LoginId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly AddUserCommand Command = new(EmailAddress, "Ana", "Lopez", RoleId);

    private Mock<IMembershipReader> _reader = null!;
    private Mock<IMembershipWriter> _writer = null!;
    private Mock<IPublisher> _publisher = null!;
    private AddUserCommandHandler _handler = null!;
    private AccessCodeDto? _stored;

    [SetUp]
    public void SetUp()
    {
        _reader = new Mock<IMembershipReader>();
        _writer = new Mock<IMembershipWriter>();
        _publisher = new Mock<IPublisher>();
        _reader.Setup(r => r.GetUsernamesStartingWithAsync(AccountId, "ana", It.IsAny<CancellationToken>())).ReturnsAsync(["ana", "anabel"]);
        _writer.Setup(w => w.CreatePendingAsync(It.IsAny<NewMembershipDto>(), LoginId, It.IsAny<AccessCodeDto>(), It.IsAny<CancellationToken>()))
            .Callback<NewMembershipDto, Guid, AccessCodeDto, CancellationToken>((_, _, accessCode, _) => _stored = accessCode)
            .ReturnsAsync(UserId);
        _writer.Setup(w => w.IssueAccessCodeAsync(UserId, It.IsAny<AccessCodeDto>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, AccessCodeDto, CancellationToken>((_, accessCode, _) => _stored = accessCode);

        var users = new Mock<IUserReader>();
        users.Setup(r => r.GetUserAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserVm { UserId = UserId, Username = "ana", AccountId = AccountId, Active = true, Roles = [new RoleVm(RoleId, Roles.User)] });

        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.AccountId).Returns(AccountId);
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.User);

        _handler = new AddUserCommandHandler(_reader.Object, _writer.Object, users.Object, _publisher.Object, principal.Object);
    }

    private void Existing(MembershipLookupVm lookup)
        => _reader.Setup(r => r.FindAsync(AccountId, EmailAddress, It.IsAny<CancellationToken>())).ReturnsAsync(lookup);

    private Task<AddedUserVm> AddAsync() => _handler.Handle(Command, CancellationToken.None);

    [Test]
    public async Task ANewAddress_GetsALoginWithATemporaryPassword()
    {
        Existing(default);
        string? generated = null;
        _writer.Setup(w => w.CreateWithLoginAsync(It.IsAny<NewMembershipDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<NewMembershipDto, string, CancellationToken>((_, password, _) => generated = password)
            .ReturnsAsync(UserId);

        var added = await AddAsync();

        Assert.Multiple(() =>
        {
            Assert.That(added.UserId, Is.EqualTo(UserId));
            Assert.That(added.TemporaryPassword, Is.EqualTo(generated));
            Assert.That(PasswordPolicy.Failures(added.TemporaryPassword), Is.Empty);
            Assert.That(added.AccessCode, Is.Null);
        });
        _writer.Verify(w => w.CreateWithLoginAsync(new NewMembershipDto(AccountId, EmailAddress, "ana2", "Ana", "Lopez", RoleId), generated!, It.IsAny<CancellationToken>()), Times.Once);
        _publisher.Verify(p => p.Publish(It.Is<UserCreated.Notification>(n => n.User.UserId == UserId && n.User.Role == Roles.User), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task AKnownAddress_GetsAPendingMembershipAndAnAccessCode()
    {
        Existing(new MembershipLookupVm(LoginId, null, false));

        var added = await AddAsync();

        AssertHoldsTheStoredCode(added);
        _publisher.Verify(p => p.Publish(It.IsAny<UserCreated.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task APendingMembershipHere_GetsANewCode_AndNoSecondReplicaRow()
    {
        Existing(new MembershipLookupVm(LoginId, UserId, true));

        var added = await AddAsync();

        AssertHoldsTheStoredCode(added);
        _publisher.Verify(p => p.Publish(It.IsAny<UserCreated.Notification>(), It.IsAny<CancellationToken>()), Times.Never);
        _publisher.Verify(p => p.Publish(It.IsAny<UserUpdated.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ALoginThatOpensNothing_IsLinkedWithoutACode_ButWithANewPassword(bool alreadyInvited)
    {
        Existing(new MembershipLookupVm(LoginId, alreadyInvited ? UserId : null, alreadyInvited, OpensNothing: true));
        string? replaced = null;
        _writer.Setup(w => w.CreateLinkedAsync(It.IsAny<NewMembershipDto>(), LoginId, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<NewMembershipDto, Guid, string, CancellationToken>((_, _, password, _) => replaced = password)
            .ReturnsAsync(UserId);
        _writer.Setup(w => w.LinkAsync(UserId, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, string, CancellationToken>((_, password, _) => replaced = password);

        var added = await AddAsync();

        Assert.That(replaced, Is.Not.Null);
        Assert.That(added, Is.EqualTo(new AddedUserVm(UserId, replaced, null)));
    }

    [Test]
    public async Task AUsableMembershipHere_ReturnsNoSecret()
    {
        Existing(new MembershipLookupVm(LoginId, UserId, false));

        var added = await AddAsync();

        Assert.That(added, Is.EqualTo(new AddedUserVm(UserId, null, null)));
        _writer.Verify(w => w.EnsureRoleAsync(UserId, RoleId, It.IsAny<CancellationToken>()), Times.Once);
        _writer.Verify(w => w.IssueAccessCodeAsync(It.IsAny<Guid>(), It.IsAny<AccessCodeDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static IEnumerable<TestCaseData> Outcomes()
    {
        yield return new TestCaseData(default(MembershipLookupVm), LoginAuditActions.UserAdded).SetName("a new address");
        yield return new TestCaseData(new MembershipLookupVm(LoginId, null, false), LoginAuditActions.UserAdded).SetName("a known address");
        yield return new TestCaseData(new MembershipLookupVm(LoginId, UserId, true), LoginAuditActions.AccessCodeIssued).SetName("a membership still pending");
    }

    [TestCaseSource(nameof(Outcomes))]
    public async Task WhatWasDone_IsAuditedUnderItsOwnName(MembershipLookupVm existing, string action)
    {
        Existing(existing);
        _writer.Setup(w => w.CreateWithLoginAsync(It.IsAny<NewMembershipDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(UserId);

        await AddAsync();

        Assert.That(Audited(), Is.EqualTo(new[] { action }));
    }

    [Test]
    public async Task SomeoneAlreadyHere_LeavesARecordOnlyOfARoleTheyDidNotHold()
    {
        Existing(new MembershipLookupVm(LoginId, UserId, false));

        await AddAsync();
        Assert.That(Audited(), Is.Empty);

        _writer.Setup(w => w.EnsureRoleAsync(UserId, RoleId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await AddAsync();
        Assert.That(Audited(), Is.EqualTo(new[] { LoginAuditActions.UserRoleAssigned }));
    }

    private void AssertHoldsTheStoredCode(AddedUserVm added)
        => Assert.Multiple(() =>
        {
            Assert.That(added.UserId, Is.EqualTo(UserId));
            Assert.That(added.TemporaryPassword, Is.Null);
            Assert.That(OneTimeCode.Matches(_stored!.Value.Hash, added.AccessCode!), Is.True);
        });

    private List<string> Audited()
        => [.. _publisher.Invocations
            .Select(call => call.Arguments[0])
            .OfType<SecurityAuditForwarder.Notification>()
            .Where(audit => audit.AuditEvent.AccountId == AccountId)
            .Select(audit => audit.AuditEvent.Action)];
}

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
using Common.Application.Interfaces;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Application.Logins.Commands;
using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Logins;

namespace Application.UnitTests.Logins;

[TestFixture]
public class AccessCodeHandlerTests
{
    private const string Code = "12345678";

    private static readonly Guid CallerId = Guid.NewGuid();
    private static readonly Guid CallerAccountId = Guid.NewGuid();
    private static readonly PendingAccessCodeVm Waiting = new(Guid.NewGuid(), Guid.NewGuid(), OneTimeCode.Hash(Code), DateTimeOffset.UtcNow.AddDays(1));

    private Mock<IMembershipReader> _reader = null!;
    private Mock<IMembershipWriter> _writer = null!;
    private Mock<IUserReader> _users = null!;
    private Mock<IPublisher> _publisher = null!;
    private Mock<IUser> _user = null!;
    private Mock<ICurrentPrincipal> _principal = null!;

    [SetUp]
    public void SetUp()
    {
        _reader = new Mock<IMembershipReader>();
        _writer = new Mock<IMembershipWriter>();
        _users = new Mock<IUserReader>();
        _publisher = new Mock<IPublisher>();
        _user = new Mock<IUser>();
        _user.SetupGet(u => u.Id).Returns(CallerId.ToString());
        _principal = new Mock<ICurrentPrincipal>();
        _principal.SetupGet(p => p.AccountId).Returns(CallerAccountId);
    }

    private void WaitingOnTheCallersLogin(params PendingAccessCodeVm[] waiting)
        => _reader.Setup(r => r.GetPendingAccessCodesAsync(CallerId, It.IsAny<CancellationToken>())).ReturnsAsync(waiting);

    private Task<bool> RedeemAsync(string code)
        => new RedeemAccessCodeCommandHandler(_reader.Object, _writer.Object, _user.Object, _publisher.Object, _principal.Object)
            .Handle(new RedeemAccessCodeCommand(code), CancellationToken.None);

    private async Task AssertRefusedAsync(string code)
    {
        var refusal = await Assert.ThrowsAsync<ConflictException>(() => RedeemAsync(code));

        Assert.That(refusal!.Code, Is.EqualTo(LoginErrorCodes.AccessCodeInvalid));
        _writer.Verify(w => w.RecordAccessCodeFailureAsync(CallerId, It.IsAny<CancellationToken>()), Times.Once);
        _writer.Verify(w => w.RedeemAccessCodeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _publisher.VerifyNoOtherCalls();
    }

    private Task<string> IssueAsync(Guid userId)
        => new IssueAccessCodeCommandHandler(_writer.Object, _users.Object, _publisher.Object, _principal.Object)
            .Handle(new IssueAccessCodeCommand(userId), CancellationToken.None);

    private Guid Membership(bool linkPending)
    {
        var userId = Guid.NewGuid();
        _users.Setup(r => r.GetUserAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserVm { UserId = userId, LinkPending = linkPending });
        return userId;
    }

    [Test]
    public async Task Redeem_OpensTheMembershipThatHoldsTheCode_AndIsAuditedOnItsAccount()
    {
        WaitingOnTheCallersLogin(Waiting);

        var result = await RedeemAsync($" {Code} ");

        Assert.That(result, Is.True);
        _writer.Verify(w => w.RedeemAccessCodeAsync(CallerId, Waiting.UserId, It.IsAny<CancellationToken>()), Times.Once);
        _writer.Verify(w => w.RecordAccessCodeFailureAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _publisher.Verify(p => p.Publish(
            It.Is<SecurityAuditForwarder.Notification>(n =>
                n.AuditEvent.Action == LoginAuditActions.AccessCodeRedeemed
                && n.AuditEvent.AccountId == Waiting.AccountId
                && n.AuditEvent.ResourceId == Waiting.UserId.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Redeem_AWrongCode_CountsAgainstTheWaitingMemberships()
    {
        WaitingOnTheCallersLogin(Waiting);

        await AssertRefusedAsync("00000000");
    }

    [Test]
    public async Task Redeem_AnExpiredCode_IsTheSameRefusal()
    {
        WaitingOnTheCallersLogin(Waiting with { ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1) });

        await AssertRefusedAsync(Code);
    }

    [Test]
    public async Task Redeem_WithNothingWaiting_IsTheSameRefusal()
    {
        WaitingOnTheCallersLogin();

        await AssertRefusedAsync(Code);
    }

    [Test]
    public async Task Issue_StoresOnlyTheHash_ReturnsTheCodeOnce_AndIsAudited()
    {
        var userId = Membership(linkPending: true);
        AccessCodeDto? stored = null;
        _writer.Setup(w => w.IssueAccessCodeAsync(userId, It.IsAny<AccessCodeDto>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, AccessCodeDto, CancellationToken>((_, accessCode, _) => stored = accessCode);

        var code = await IssueAsync(userId);

        Assert.Multiple(() =>
        {
            Assert.That(code, Has.Length.EqualTo(AccessCodePolicy.Digits));
            Assert.That(OneTimeCode.Matches(stored!.Value.Hash, code), Is.True);
            Assert.That(stored.Value.ExpiresAt, Is.EqualTo(DateTimeOffset.UtcNow.Add(AccessCodePolicy.Validity)).Within(TimeSpan.FromMinutes(1)));
        });
        _publisher.Verify(p => p.Publish(
            It.Is<SecurityAuditForwarder.Notification>(n => n.AuditEvent.Action == LoginAuditActions.AccessCodeIssued && n.AuditEvent.AccountId == CallerAccountId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Issue_RefusesAMembershipThatIsAlreadyUsable()
    {
        var refusal = await Assert.ThrowsAsync<ConflictException>(() => IssueAsync(Membership(linkPending: false)));

        Assert.That(refusal!.Code, Is.EqualTo(LoginErrorCodes.AccessNotPending));
        _writer.VerifyNoOtherCalls();
        _publisher.VerifyNoOtherCalls();
    }
}

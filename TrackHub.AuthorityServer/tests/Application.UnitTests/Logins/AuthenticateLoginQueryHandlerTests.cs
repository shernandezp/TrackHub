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

using System.Security.Authentication;
using Common.Domain.Enums;
using Common.Domain.Extensions;
using Common.Domain.Logins;
using Microsoft.Extensions.Logging.Abstractions;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Application.UnitTests.Logins;

[TestFixture]
public class AuthenticateLoginQueryHandlerTests
{
    private const string EmailAddress = "user@mail.com";
    private const string CorrectPassword = "Correct-Horse-1";
    private const string WrongPassword = "wrong-password";

    private static readonly Guid LoginId = Guid.NewGuid();

    private Mock<ILoginReader> _reader = null!;
    private Mock<ILoginWriter> _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _reader = new Mock<ILoginReader>();
        _writer = new Mock<ILoginWriter>();
    }

    private AuthenticateLoginQueryHandler Handler() => new(
        _reader.Object,
        _writer.Object,
        new LoginMemberships(_reader.Object),
        NullLogger<AuthenticateLoginQueryHandler>.Instance);

    private void Login(int loginAttempts = 0, DateTimeOffset? lockedUntil = null, bool resetRequired = false)
        => _reader.Setup(r => r.GetCredentialAsync(EmailAddress, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoginCredentialVm(LoginId, CorrectPassword.HashPassword(), resetRequired, loginAttempts, lockedUntil, Guid.NewGuid()));

    private static MembershipStateVm Membership(bool active = true, bool linkPending = false)
        => new(Guid.NewGuid(), Guid.NewGuid(), "User", 3, Guid.NewGuid(), DateTimeOffset.UtcNow, active, linkPending);

    private void Memberships(params MembershipStateVm[] memberships)
        => _reader.Setup(r => r.GetMembershipsAsync(LoginId, It.IsAny<CancellationToken>())).ReturnsAsync(memberships);

    private Task<AuthenticatedLoginVm> SignInAsync(string password)
        => Handler().Handle(new AuthenticateLoginQuery(EmailAddress, password), CancellationToken.None);

    private async Task<string> RejectionAsync(string password)
        => (await Assert.ThrowsAsync<AuthenticationException>(() => SignInAsync(password)))!.Message;

    [Test]
    public async Task CorrectPassword_ReturnsTheUsableMemberships_AndClearsTheCounter()
    {
        Login(loginAttempts: 3);
        var usable = Membership();
        Memberships(usable, Membership(active: false), Membership(linkPending: true));

        var result = await SignInAsync(CorrectPassword);

        Assert.Multiple(() =>
        {
            Assert.That(result.LoginId, Is.EqualTo(LoginId));
            Assert.That(result.Memberships.Select(m => m.UserId), Is.EqualTo(new[] { usable.UserId }));
        });
        _writer.Verify(w => w.RecordLoginSuccessAsync(LoginId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task WrongPassword_CountsOnTheLogin_AndLocksAtTheLimit()
    {
        Login(loginAttempts: LoginLockout.MaximumFailedAttempts - 1);

        Assert.That(await RejectionAsync(WrongPassword), Is.EqualTo(LoginRejections.Credentials));

        _writer.Verify(w => w.RecordLoginFailureAsync(
            LoginId,
            LoginLockout.MaximumFailedAttempts,
            It.Is<DateTimeOffset?>(d => d > DateTimeOffset.UtcNow.AddMinutes(10)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(CorrectPassword)]
    [TestCase(WrongPassword)]
    public async Task LockedLogin_AnswersTheGenericRejection_AndCountsNothing(string password)
    {
        Login(loginAttempts: 5, lockedUntil: DateTimeOffset.UtcNow.AddMinutes(10));

        Assert.That(await RejectionAsync(password), Is.EqualTo(LoginRejections.Credentials), "a distinct answer to the right password would confirm it");
        _writer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task UnknownAddress_AnswersTheGenericRejection()
    {
        Assert.That(await RejectionAsync(CorrectPassword), Is.EqualTo(LoginRejections.Credentials));
        _writer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task PasswordChangeRequired_IsDisclosedOnlyAfterTheRightPassword()
    {
        Login(resetRequired: true);
        Memberships(Membership());

        Assert.Multiple(async () =>
        {
            Assert.That(await RejectionAsync(WrongPassword), Is.EqualTo(LoginRejections.Credentials));
            Assert.That(await RejectionAsync(CorrectPassword), Is.EqualTo(LoginRejections.PasswordChangeRequired));
        });
        _writer.Verify(w => w.RecordLoginSuccessAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task NoUsableMembership_IsRefusedAsInactive()
    {
        Login();
        Memberships(Membership(active: false), Membership(linkPending: true));

        Assert.That(await RejectionAsync(CorrectPassword), Is.EqualTo(LoginRejections.Inactive));
    }

}

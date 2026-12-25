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

using System.Security.Claims;
using Common.Domain.Enums;
using Moq;
using OpenIddict.Abstractions;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;
using TrackHub.AuthorityServer.Web.Endpoints;
using TrackHub.AuthorityServer.Web.Helpers;

namespace TrackHub.AuthorityServer.Web.UnitTests;

[TestFixture]
public class AuthorizationHandlerMembershipTests
{
    private static readonly Guid LoginId = Guid.NewGuid();

    private static readonly MembershipStateVm Manager = SignInFixtures.Membership("Manager");
    private static readonly MembershipStateVm User = SignInFixtures.Membership("User");

    private Mock<ILoginReader> _logins = null!;
    private AuthorizationHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _logins = new Mock<ILoginReader>();
        _logins.Setup(r => r.GetMembershipsAsync(LoginId, It.IsAny<CancellationToken>())).ReturnsAsync([User, Manager]);
        _handler = SignInFixtures.NewAuthorizationHandler(_logins.Object);
    }

    private static ClaimsPrincipal Cookie()
        => new(new ClaimsIdentity([new Claim("principal_type", "User"), new Claim(SubjectValidity.LoginIdClaim, LoginId.ToString())], "test"));

    private static OpenIddictRequest Request(Guid? accountId = null)
    {
        var request = new OpenIddictRequest();
        if (accountId is not null)
        {
            request.SetParameter(TokenPrincipals.AccountIdParameter, accountId.ToString());
        }

        return request;
    }

    private Task<ClaimsPrincipal?> AuthorizeAsync(Guid? accountId = null)
        => _handler.UserPrincipalAsync(Cookie(), Request(accountId), CancellationToken.None);

    private static void AssertTokenIsFor(ClaimsPrincipal? principal, MembershipStateVm membership)
        => Assert.Multiple(() =>
        {
            Assert.That(principal!.FindFirst(OpenIddictConstants.Claims.Subject)?.Value, Is.EqualTo(membership.UserId.ToString()));
            Assert.That(principal.FindFirst("account_id")?.Value, Is.EqualTo(membership.AccountId.ToString()));
            Assert.That(principal.FindFirst(ClaimTypes.Role)?.Value, Is.EqualTo(membership.Role));
            Assert.That(principal.FindFirst("security_stamp")?.Value, Is.EqualTo(membership.SecurityStamp.ToString()));
            Assert.That(principal.FindFirst("login_id")?.Value, Is.EqualTo(LoginId.ToString()));
        });

    [Test]
    public async Task WithoutAnAccount_TheDefaultMembershipIsUsed()
        => AssertTokenIsFor(await AuthorizeAsync(), Manager);

    [Test]
    public async Task TheRequestedAccountIsUsed_WhenTheLoginHasItUsable()
        => AssertTokenIsFor(await AuthorizeAsync(User.AccountId), User);

    [Test]
    public async Task AnAccountTheLoginCannotUse_FallsBackToTheDefault()
        => AssertTokenIsFor(await AuthorizeAsync(Guid.NewGuid()), Manager);

    [Test]
    public async Task APendingMembership_IsNeverSelected()
    {
        var pending = SignInFixtures.Membership("User", linkPending: true);
        _logins.Setup(r => r.GetMembershipsAsync(LoginId, It.IsAny<CancellationToken>())).ReturnsAsync([pending, Manager]);

        AssertTokenIsFor(await AuthorizeAsync(pending.AccountId), Manager);
    }

    [Test]
    public async Task NoUsableMembership_MintsNothing()
    {
        _logins.Setup(r => r.GetMembershipsAsync(LoginId, It.IsAny<CancellationToken>())).ReturnsAsync([SignInFixtures.Membership("User", active: false)]);

        Assert.That(await AuthorizeAsync(), Is.Null);
    }

    [Test]
    public async Task ACookieThatNamesNoLogin_MintsNothing()
    {
        var staleCookie = new ClaimsPrincipal(new ClaimsIdentity([new Claim("user_id", Guid.NewGuid().ToString())], "test"));

        Assert.That(await _handler.UserPrincipalAsync(staleCookie, Request(), CancellationToken.None), Is.Null);
    }
}

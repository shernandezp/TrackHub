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
public class TokenHandlerAccountExchangeTests
{
    private const string WebScope = "web_scope";

    private static readonly Guid LoginId = Guid.NewGuid();
    private static readonly MembershipStateVm Current = SignInFixtures.Membership("User");
    private static readonly MembershipStateVm Target = SignInFixtures.Membership("User");

    private Mock<ILoginReader> _logins = null!;
    private TokenHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _logins = new Mock<ILoginReader>();
        Memberships(Current, Target);
        _logins.Setup(r => r.GetMembershipSessionAsync(Current.UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MembershipSessionVm(true, false, Current.SecurityStamp, new LoginSessionVm(false, null, Guid.NewGuid())));

        _handler = SignInFixtures.NewTokenHandler(_logins.Object);
    }

    private void Memberships(params MembershipStateVm[] memberships)
        => _logins.Setup(r => r.GetMembershipsAsync(LoginId, It.IsAny<CancellationToken>())).ReturnsAsync(memberships);

    private static ClaimsPrincipal Subject(Guid? stamp = null, string principalType = "User")
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("principal_type", principalType),
            new Claim("user_id", Current.UserId.ToString()),
            new Claim("account_id", Current.AccountId.ToString()),
            new Claim(SubjectValidity.LoginIdClaim, LoginId.ToString()),
            new Claim(SubjectValidity.SecurityStampClaim, (stamp ?? Current.SecurityStamp).ToString())
        ], "test"));
        principal.SetScopes(WebScope, OpenIddictConstants.Scopes.OfflineAccess);
        return principal;
    }

    private Task<ClaimsPrincipal?> ExchangeAsync(ClaimsPrincipal? subject, Guid? accountId)
        => _handler.ExchangeForAccountAsync(subject, accountId, CancellationToken.None);

    [Test]
    public async Task AUsableMembershipOfTheSameLogin_GetsATokenForItsAccount_ThatCannotBeRefreshed()
    {
        var principal = await ExchangeAsync(Subject(), Target.AccountId);

        Assert.Multiple(() =>
        {
            Assert.That(principal!.FindFirst(OpenIddictConstants.Claims.Subject)?.Value, Is.EqualTo(Target.UserId.ToString()));
            Assert.That(principal.FindFirst("account_id")?.Value, Is.EqualTo(Target.AccountId.ToString()));
            Assert.That(principal.FindFirst("security_stamp")?.Value, Is.EqualTo(Target.SecurityStamp.ToString()));
            Assert.That(principal.FindFirst("login_id")?.Value, Is.EqualTo(LoginId.ToString()));
            Assert.That(principal.GetScopes(), Is.EqualTo(new[] { WebScope }), "without offline_access no refresh token is issued");
        });
    }

    [Test]
    public async Task AMembershipOfAnotherLogin_IsRefused()
    {
        var foreign = SignInFixtures.Membership("User");

        Assert.That(await ExchangeAsync(Subject(), foreign.AccountId), Is.Null);
    }

    [Test]
    public async Task APendingOrInactiveTarget_IsRefused()
    {
        var pending = SignInFixtures.Membership("User", linkPending: true);
        var inactive = SignInFixtures.Membership("User", active: false);
        Memberships(Current, pending, inactive);

        Assert.Multiple(async () =>
        {
            Assert.That(await ExchangeAsync(Subject(), pending.AccountId), Is.Null);
            Assert.That(await ExchangeAsync(Subject(), inactive.AccountId), Is.Null);
        });
    }

    [Test]
    public async Task ASubjectThatIsNoLongerValid_IsRefused()
        => Assert.That(await ExchangeAsync(Subject(stamp: Guid.NewGuid()), Target.AccountId), Is.Null);

    [Test]
    public async Task ASubjectThatIsNotAUserOfALogin_IsRefused()
    {
        var withoutLogin = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("principal_type", "User"),
            new Claim("user_id", Current.UserId.ToString()),
            new Claim(SubjectValidity.SecurityStampClaim, Current.SecurityStamp.ToString())
        ], "test"));

        Assert.Multiple(async () =>
        {
            Assert.That(await ExchangeAsync(withoutLogin, Target.AccountId), Is.Null);
            Assert.That(await ExchangeAsync(Subject(principalType: "Staff"), Target.AccountId), Is.Null);
            Assert.That(await ExchangeAsync(Subject(principalType: "ServiceClient"), Target.AccountId), Is.Null);
            Assert.That(await ExchangeAsync(null, Target.AccountId), Is.Null);
        });
    }

    [Test]
    public async Task ARequestThatNamesNoAccount_IsRefused()
        => Assert.That(await ExchangeAsync(Subject(), null), Is.Null);

    [TestCase(OpenIddictConstants.TokenTypeIdentifiers.AccessToken, null, true)]
    [TestCase(OpenIddictConstants.TokenTypeIdentifiers.AccessToken, OpenIddictConstants.TokenTypeIdentifiers.AccessToken, true)]
    [TestCase(OpenIddictConstants.TokenTypeIdentifiers.RefreshToken, null, false)]
    [TestCase(OpenIddictConstants.TokenTypeIdentifiers.AccessToken, OpenIddictConstants.TokenTypeIdentifiers.RefreshToken, false)]
    [TestCase(null, null, false)]
    public void AnExchange_TakesAnAccessToken_AndGivesAnAccessToken(string? subjectTokenType, string? requestedTokenType, bool served)
        => Assert.That(
            TokenHandler.ExchangesAccessTokens(new OpenIddictRequest { SubjectTokenType = subjectTokenType, RequestedTokenType = requestedTokenType }),
            Is.EqualTo(served));
}
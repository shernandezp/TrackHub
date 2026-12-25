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

using TrackHub.AuthorityServer.Web.Helpers;
using System.Security.Claims;
using OpenIddict.Abstractions;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Web.UnitTests;

[TestFixture]
public class TokenHandlerPasswordGrantTests
{
    private static readonly Guid Stamp = Guid.NewGuid();

    private static readonly Guid LoginId = Guid.NewGuid();

    private static MembershipVm Membership(Guid userId, Guid accountId, string? role) => new(
        userId, accountId, role, role is null ? null : 3, Stamp, DateTimeOffset.UtcNow);

    [Test]
    public void CreateUserPrincipal_CarriesTheUserClaimsForTheAccessToken()
    {
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        var principal = TokenPrincipals.ForUser(Membership(userId, accountId, "Administrator"), LoginId);

        Assert.Multiple(() =>
        {
            Assert.That(principal.FindFirst(OpenIddictConstants.Claims.Subject)?.Value, Is.EqualTo(userId.ToString()));
            Assert.That(principal.FindFirst("principal_type")?.Value, Is.EqualTo("User"));
            Assert.That(principal.FindFirst("user_id")?.Value, Is.EqualTo(userId.ToString()));
            Assert.That(principal.FindFirst("account_id")?.Value, Is.EqualTo(accountId.ToString()));
            Assert.That(principal.FindFirst("login_id")?.Value, Is.EqualTo(LoginId.ToString()));
            Assert.That(principal.FindFirst("security_stamp")?.Value, Is.EqualTo(Stamp.ToString()), "the membership's stamp, so ending one account's access leaves the others");
            Assert.That(principal.FindFirst(ClaimTypes.Role)?.Value, Is.EqualTo("Administrator"));
            Assert.That(principal.Claims.All(c => c.GetDestinations().Contains(OpenIddictConstants.Destinations.AccessToken)), Is.True);
        });
    }

    [Test]
    public void CreateUserPrincipal_UserWithoutRole_OmitsTheRoleClaim()
    {
        var principal = TokenPrincipals.ForUser(Membership(Guid.NewGuid(), Guid.NewGuid(), null), LoginId);

        Assert.That(principal.FindFirst(ClaimTypes.Role), Is.Null);
    }

    [TestCase("not-a-guid")]
    [TestCase(null)]
    public void RequestedAccountId_IsNothing_WithoutAValidParameter(string? value)
    {
        var request = new OpenIddictRequest();
        request.SetParameter(TokenPrincipals.AccountIdParameter, value);

        Assert.That(TokenPrincipals.RequestedAccountId(request), Is.Null);
    }

    [Test]
    public void RequestedAccountId_ReadsTheAccountTheCallerAskedFor()
    {
        var accountId = Guid.NewGuid();
        var request = new OpenIddictRequest();
        request.SetParameter(TokenPrincipals.AccountIdParameter, accountId.ToString());

        Assert.That(TokenPrincipals.RequestedAccountId(request), Is.EqualTo(accountId));
    }
}

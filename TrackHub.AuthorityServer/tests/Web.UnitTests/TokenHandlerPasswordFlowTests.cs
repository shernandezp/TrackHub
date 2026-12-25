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

using System.Collections.Immutable;
using System.Security.Authentication;
using System.Security.Claims;
using Common.Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;
using TrackHub.AuthorityServer.Web.Endpoints;
using TrackHub.AuthorityServer.Web.Helpers;

namespace TrackHub.AuthorityServer.Web.UnitTests;

[TestFixture]
public class TokenHandlerPasswordFlowTests
{
    private static readonly Guid LoginId = Guid.NewGuid();
    private static readonly MembershipVm Home = new(Guid.NewGuid(), Guid.NewGuid(), "User", 3, Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-9));
    private static readonly MembershipVm Client = new(Guid.NewGuid(), Guid.NewGuid(), "User", 3, Guid.NewGuid(), DateTimeOffset.UtcNow);

    private Mock<ISender> _sender = null!;
    private Mock<ILoginReader> _logins = null!;
    private TokenHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _sender = new Mock<ISender>();
        _logins = new Mock<ILoginReader>();
        _handler = SignInFixtures.NewTokenHandler(_logins.Object);
    }

    private HttpContext PasswordRequest(Guid? accountId = null)
    {
        var request = new OpenIddictRequest
        {
            GrantType = OpenIddictConstants.GrantTypes.Password,
            ClientId = "mobile_client",
            Username = "ana@example.com",
            Password = "a password",
        };
        if (accountId is { } requested)
        {
            request.SetParameter(TokenPrincipals.AccountIdParameter, requested.ToString());
        }

        var scopes = new Mock<IOpenIddictScopeManager>();
        scopes.Setup(s => s.ListResourcesAsync(It.IsAny<ImmutableArray<string>>(), It.IsAny<CancellationToken>())).Returns(AsyncEnumerable.Empty<string>());
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(_sender.Object).AddSingleton(scopes.Object).BuildServiceProvider(),
        };
        context.Features.Set(new OpenIddictServerAspNetCoreFeature { Transaction = new OpenIddictServerTransaction { Request = request } });
        return context;
    }

    private void SignsIn()
        => _sender.Setup(s => s.Send(It.IsAny<AuthenticateLoginQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthenticatedLoginVm(LoginId, Guid.NewGuid(), [Client, Home]));

    private async Task<ClaimsPrincipal> TokenForAsync(Guid? accountId)
        => ((SignInHttpResult)await _handler.Exchange(PasswordRequest(accountId))).Principal;

    [Test]
    public async Task ThePasswordGrant_IssuesTheDefaultMembership_WhenNoAccountIsAsked()
    {
        SignsIn();

        var principal = await TokenForAsync(null);

        Assert.That((principal.FindFirst("account_id")?.Value, principal.FindFirst("login_id")?.Value), Is.EqualTo((Home.AccountId.ToString(), LoginId.ToString())));
    }

    [Test]
    public async Task ThePasswordGrant_IssuesTheAccountAskedFor_AndFallsBackWhenTheLoginCannotUseIt()
    {
        SignsIn();

        Assert.Multiple(async () =>
        {
            Assert.That((await TokenForAsync(Client.AccountId)).FindFirst("account_id")?.Value, Is.EqualTo(Client.AccountId.ToString()));
            Assert.That((await TokenForAsync(Guid.NewGuid())).FindFirst("account_id")?.Value, Is.EqualTo(Home.AccountId.ToString()));
        });
    }

    [Test]
    public async Task APasswordThatStillHasToBeReplaced_IsAnInvalidGrant_ThatSaysSo()
    {
        _sender.Setup(s => s.Send(It.IsAny<AuthenticateLoginQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AuthenticationException(LoginRejections.PasswordChangeRequired));

        var refusal = ((ForbidHttpResult)await _handler.Exchange(PasswordRequest())).Properties!;

        Assert.That(
            (refusal.Items[OpenIddictServerAspNetCoreConstants.Properties.Error], refusal.Items[OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription]),
            Is.EqualTo((OpenIddictConstants.Errors.InvalidGrant, LoginRejections.PasswordChangeRequired)));
    }


}

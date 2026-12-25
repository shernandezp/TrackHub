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
using Common.Mediator;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Security.Authentication;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;
using TrackHub.AuthorityServer.Web.Controllers;
using TrackHub.AuthorityServer.Web.Models;

namespace TrackHub.AuthorityServer.Web.UnitTests;

[TestFixture]
public class LoginControllerTests
{
    private Mock<ISender> _sender = null!;
    private Mock<IAuthenticationService> _authentication = null!;
    private ClaimsPrincipal? _signedInPrincipal;
    private LoginController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _sender = new Mock<ISender>();
        _signedInPrincipal = null;
        _authentication = new Mock<IAuthenticationService>();
        _authentication
            .Setup(a => a.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string?>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties?>()))
            .Callback<HttpContext, string?, ClaimsPrincipal, AuthenticationProperties?>((_, _, principal, _) => _signedInPrincipal = principal)
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection()
            .AddSingleton(_authentication.Object)
            .BuildServiceProvider();

        // A configured portal origin so the login view can render its status-page link.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AllowedCorsOrigins"] = "https://portal.test" })
            .Build();

        _controller = new LoginController(_sender.Object, Mock.Of<IStringLocalizer<LoginController>>(), NullLogger<LoginController>.Instance, configuration)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = services }
            }
        };
    }

    [TearDown]
    public void TearDown() => _controller.Dispose();

    private static readonly Guid Stamp = Guid.NewGuid();

    private static readonly Guid LoginId = Guid.NewGuid();

    private static LoginViewModel Credentials() => new() { Email = "email@mail.com", Password = "12345678", ReturnUrl = "/connect/authorize?client_id=web_client" };

    private void SignInAnswers(AuthenticatedLoginVm login)
        => _sender.Setup(s => s.Send(It.IsAny<AuthenticateLoginQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(login);

    private void SignInIsRefused(string reason)
    {
        _sender.Setup(s => s.Send(It.IsAny<AuthenticateLoginQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new AuthenticationException(reason));
        _controller.TempData = Mock.Of<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionary>();
    }

    [Test]
    public async Task Index_SignsInACookieThatNamesTheLoginAndNoAccount()
    {
        SignInAnswers(new AuthenticatedLoginVm(LoginId, Stamp, [new MembershipVm(Guid.NewGuid(), Guid.NewGuid(), "Manager", 2, Guid.NewGuid(), DateTimeOffset.UtcNow)]));

        var result = await _controller.Index(Credentials());

        Assert.That(result, Is.TypeOf<RedirectResult>());
        Assert.That(_signedInPrincipal, Is.Not.Null, "the login must sign in a cookie principal");
        Assert.Multiple(() =>
        {
            Assert.That(_signedInPrincipal!.FindFirst("login_id")?.Value, Is.EqualTo(LoginId.ToString()));
            Assert.That(_signedInPrincipal.FindFirst("principal_type")?.Value, Is.EqualTo("User"));
            Assert.That(_signedInPrincipal.FindFirst("security_stamp")?.Value, Is.EqualTo(Stamp.ToString()), "the authorize endpoint re-validates the cookie against the login's stamp");
            Assert.That(_signedInPrincipal.FindFirst("user_id"), Is.Null, "the account is chosen on each authorize request");
            Assert.That(_signedInPrincipal.FindFirst("account_id"), Is.Null);
            Assert.That(_signedInPrincipal.FindFirst(ClaimTypes.Role), Is.Null);
        });
    }

    [Test]
    public async Task Index_RefusedSignIn_DoesNotSignIn()
    {
        SignInIsRefused(LoginRejections.Inactive);

        var result = await _controller.Index(Credentials());

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(_signedInPrincipal, Is.Null);
        Assert.That(((LoginViewModel)((ViewResult)result).Model!).PasswordChangeUrl, Is.Null);
    }

    [Test]
    public async Task Index_PasswordChangeRequired_PointsToThePortalPageWithoutThePassword()
    {
        SignInIsRefused(LoginRejections.PasswordChangeRequired);

        var result = await _controller.Index(Credentials());

        var link = new Uri(((LoginViewModel)((ViewResult)result).Model!).PasswordChangeUrl!);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query);

        Assert.Multiple(() =>
        {
            Assert.That(_signedInPrincipal, Is.Null);
            Assert.That(link.GetLeftPart(UriPartial.Path), Is.EqualTo("https://portal.test/account/password"));
            Assert.That(query.Keys, Is.EqualTo(new[] { "email" }));
            Assert.That(query["email"].ToString(), Is.EqualTo("email@mail.com"));
        });
    }
}

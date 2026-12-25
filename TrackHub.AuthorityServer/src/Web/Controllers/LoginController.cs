// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using Microsoft.AspNetCore.RateLimiting;
using TrackHub.AuthorityServer.Web.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Authorization;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;
using System.Security.Authentication;
using Microsoft.Extensions.Localization;
using Common.Application.Exceptions;
using TrackHub.AuthorityServer.Application.Staff.Queries.AuthenticateStaff;
using TrackHub.AuthorityServer.Web.Models;

namespace TrackHub.AuthorityServer.Web.Controllers;

public class LoginController(ISender sender, IStringLocalizer<LoginController> localizer, ILogger<LoginController> logger, IConfiguration configuration) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Index(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel { PlatformStatusUrl = PlatformStatusUrl() });
    }

    // The portal's public status page, so a user whose sign-in failed can check whether the platform
    // is the cause. Null when no usable portal origin is configured; the view then omits the link.
    private string? PlatformStatusUrl() => PortalUrl("/status");

    // The password never travels in the link: the person types it on the portal page.
    private string? PasswordChangeUrl(string emailAddress)
        => PortalUrl("/account/password") is { } page ? QueryHelpers.AddQueryString(page, "email", emailAddress) : null;

    private string? PortalUrl(string path)
    {
        var origin = configuration.GetAllowedCorsOrigins().FirstOrDefault();

        return Uri.TryCreate(origin, UriKind.Absolute, out var baseUri)
            ? new Uri(baseUri, path).ToString()
            : null;
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(CredentialRateLimit.Policy)]
    public async Task<IActionResult> Index(LoginViewModel model)
    {
        model.ReturnUrl = LocalReturnUrl(model.ReturnUrl);

        ViewData["ReturnUrl"] = model.ReturnUrl;
        // Re-resolved on every POST: a failed sign-in re-renders this view, and that is
        // precisely when the user needs the status link (it is not round-tripped by the form).
        model.PlatformStatusUrl = PlatformStatusUrl();

        if (!ModelState.IsValid)
        {
            model.AuthenticationFailed = true;
            model.AuthenticationFailedMessage = localizer["CorrectErrors"];
            return View(model);
        }

        try
        {
            if (IsStaffMobileLogin(model.ReturnUrl))
            {
                var staff = await sender.Send(new AuthenticateStaffQuery(model.Email, model.Password));
                var staffClaims = new List<Claim>
                {
                    new(ClaimTypes.Sid, staff.StaffId.ToString()),
                    new(TokenClaims.PrincipalType, TokenClaims.Staff),
                    new(TokenClaims.StaffId, staff.StaffId.ToString()),
                    new(TokenClaims.StaffCredentialId, staff.StaffCredentialId.ToString()),
                    new(TokenClaims.AccountId, staff.AccountId.ToString()),
                    new(TokenClaims.ClientId, TokenClaims.StaffMobileClientId),
                    new(SubjectValidity.SecurityStampClaim, staff.SecurityStamp.ToString())
                };

                await SignInAsync(staffClaims);
                return Redirect(model.ReturnUrl);
            }

            // The cookie names the login only: the authorize endpoint picks the account per request.
            var login = await sender.Send(new AuthenticateLoginQuery(model.Email, model.Password));

            var claims = new List<Claim>
            {
                new(ClaimTypes.Sid, $"{login.LoginId}"),
                new(TokenClaims.PrincipalType, TokenClaims.User),
                new(SubjectValidity.LoginIdClaim, $"{login.LoginId}"),
                new(SubjectValidity.SecurityStampClaim, $"{login.SecurityStamp}")
            };

            await SignInAsync(claims);

            return Redirect(model.ReturnUrl);
        }
        catch (AuthenticationException ex)
        {
            model.AuthenticationFailedMessage = localizer[ex.Message] ?? localizer["UnknownError"];
            if (ex.Message == LoginRejections.PasswordChangeRequired)
            {
                model.PasswordChangeUrl = PasswordChangeUrl(model.Email);
            }
        }
        catch (ValidationException ex)
        {
            var messages = ex.Errors.SelectMany(e => e.Value);
            model.AuthenticationFailedMessage = string.Join(" ", messages);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during login attempt for {Email}", model.Email);
            model.AuthenticationFailedMessage = localizer["UnknownError"];
        }

        model.AuthenticationFailed = true;
        return View(model);
    }

    private Task SignInAsync(IEnumerable<Claim> claims)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        SessionLifetime.Begin(principal, DateTimeOffset.UtcNow);
        return HttpContext.SignInAsync(principal);
    }

    // Parses client_id instead of a substring match, which would also hit the text inside a state or
    // redirect_uri parameter.
    private static bool IsStaffMobileLogin(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return false;
        }

        var queryStart = returnUrl.IndexOf('?', StringComparison.Ordinal);
        if (queryStart < 0)
        {
            return false;
        }

        var query = QueryHelpers.ParseQuery(returnUrl[queryStart..]);
        return query.TryGetValue(TokenClaims.ClientId, out var clientId)
            && string.Equals(clientId.ToString(), TokenClaims.StaffMobileClientId, StringComparison.Ordinal);
    }

    // Same rule as IUrlHelper.IsLocalUrl, without depending on MVC's url helper being wired up.
    // An absolute or protocol-relative destination is replaced rather than rejected, so a stale
    // bookmark still completes the sign-in.
    private static string LocalReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl))
        {
            return "/";
        }

        if (returnUrl[0] == '/')
        {
            return returnUrl.Length == 1 || (returnUrl[1] != '/' && returnUrl[1] != '\\') ? returnUrl : "/";
        }

        if (returnUrl.Length > 1 && returnUrl[0] == '~' && returnUrl[1] == '/')
        {
            return returnUrl;
        }

        return "/";
    }
}

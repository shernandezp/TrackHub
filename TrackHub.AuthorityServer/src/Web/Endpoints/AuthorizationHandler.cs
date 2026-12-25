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

using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Web.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using Microsoft.AspNetCore;

namespace TrackHub.AuthorityServer.Web.Endpoints;

public sealed class AuthorizationHandler(SubjectValidity subjectValidity, LoginMemberships loginMemberships)
{
    public async Task Authorize(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest() ??
            throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        var result = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        if (!result.Succeeded)
        {
            await ChallengeWithCurrentRequestAsync(context);
            return;
        }

        var cookiePrincipal = result.Principal ?? throw new InvalidOperationException("The authentication cookie principal cannot be retrieved.");
        var isStaff = TokenClaims.IsOfKind(cookiePrincipal, TokenClaims.Staff);
        var isStaffClient = string.Equals(request.ClientId, TokenClaims.StaffMobileClientId, StringComparison.OrdinalIgnoreCase);

        // Offboarding is not effective until the cookie expires unless the subject is re-checked
        // here: the refresh grant does this, but this endpoint mints tokens from the cookie alone.
        if (!await subjectValidity.IsStillValidAsync(cookiePrincipal, context.RequestAborted) || (isStaffClient && !isStaff))
        {
            await RestartSignInAsync(context);
            return;
        }

        if (isStaff && !isStaffClient)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var claimsPrincipal = isStaff
            ? StaffPrincipal(cookiePrincipal)
            : await UserPrincipalAsync(cookiePrincipal, request, context.RequestAborted);

        if (claimsPrincipal is null)
        {
            await RestartSignInAsync(context);
            return;
        }

        SessionLifetime.Continue(cookiePrincipal, claimsPrincipal, DateTimeOffset.UtcNow);
        claimsPrincipal.SetScopes(request.GetScopes());
        await TokenPrincipals.SetResourcesAsync(context, claimsPrincipal);

        await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, claimsPrincipal);
    }

    private static ClaimsPrincipal? StaffPrincipal(ClaimsPrincipal cookiePrincipal)
    {
        var subject = cookiePrincipal.FindFirst(ClaimTypes.Sid)?.Value;
        return string.IsNullOrWhiteSpace(subject)
            ? null
            : TokenPrincipals.ForStaff(
                subject,
                RequiredClaim(cookiePrincipal, TokenClaims.StaffId),
                RequiredClaim(cookiePrincipal, TokenClaims.StaffCredentialId),
                RequiredClaim(cookiePrincipal, TokenClaims.AccountId),
                RequiredClaim(cookiePrincipal, SubjectValidity.SecurityStampClaim));
    }

    // Memberships and roles are read on every code flow, not copied from the cookie, so a
    // deactivation or a demotion takes effect on the next page load.
    internal async Task<ClaimsPrincipal?> UserPrincipalAsync(ClaimsPrincipal cookiePrincipal, OpenIddictRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(cookiePrincipal.FindFirst(SubjectValidity.LoginIdClaim)?.Value, out var loginId))
        {
            return null;
        }

        var memberships = await loginMemberships.ForSignInAsync(loginId, cancellationToken);
        var membership = MembershipSelector.Select(memberships, TokenPrincipals.RequestedAccountId(request));

        return membership is null ? null : TokenPrincipals.ForUser(membership, loginId);
    }

    private static string RequiredClaim(ClaimsPrincipal principal, string type)
    {
        var value = principal.FindFirst(type)?.Value;
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The required '{type}' claim is missing.")
            : value;
    }

    private static async Task RestartSignInAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await ChallengeWithCurrentRequestAsync(context);
    }

    private static Task ChallengeWithCurrentRequestAsync(HttpContext context)
    {
        return context.ChallengeAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new AuthenticationProperties
            {
                RedirectUri = context.Request.PathBase + context.Request.Path + QueryString.Create(
                    context.Request.HasFormContentType ? [.. context.Request.Form] : context.Request.Query.ToList())
            });
    }
}

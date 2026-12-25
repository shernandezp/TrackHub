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
using OpenIddict.Abstractions;
using Common.Domain.Logins;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Web.Helpers;

/// <summary>
/// Re-validates the principal behind an existing session against current security state.
/// <para>
/// Both token issuance paths need this: the refresh grant, and the authorization endpoint, which
/// mints tokens from the SSO cookie. Without the cookie check, deactivating a user, locking them
/// out or revoking a staff credential does not end the session — the browser simply runs a fresh
/// authorization-code flow and receives new tokens.
/// </para>
/// </summary>
public sealed class SubjectValidity(
    ILoginReader loginReader,
    IStaffCredentialReader staffCredentialReader)
{
    public const string LoginIdClaim = "login_id";

    // Re-stamped by Security on deactivation, password change, lock, reset and revocation; a
    // session minted before that (or one predating the claim) no longer matches and ends here.
    public const string SecurityStampClaim = "security_stamp";

    public async Task<bool> IsStillValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (TokenClaims.IsOfKind(principal, TokenClaims.ServiceClient))
        {
            return true;
        }

        if (!Guid.TryParse(principal.FindFirst(SecurityStampClaim)?.Value, out var sessionStamp))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;

        if (SessionLifetime.HasEnded(principal, now))
        {
            return false;
        }

        if (TokenClaims.IsOfKind(principal, TokenClaims.Staff))
        {
            if (!Guid.TryParse(principal.FindFirst(TokenClaims.StaffCredentialId)?.Value, out var credentialId))
            {
                return false;
            }

            var credential = await staffCredentialReader.GetCredentialSessionAsync(credentialId, cancellationToken);
            return credential is not null
                && credential.Active
                && !credential.ResetRequired
                && !LoginLockout.IsLocked(credential.LockedUntil, now)
                && credential.SecurityStamp == sessionStamp;
        }

        // A token names the membership it was issued for; the sign-in cookie names only the login.
        var membershipId = principal.FindFirst(TokenClaims.UserId)?.Value
            ?? principal.FindFirst(OpenIddictConstants.Claims.Subject)?.Value;

        if (Guid.TryParse(membershipId, out var userId))
        {
            var membership = await loginReader.GetMembershipSessionAsync(userId, cancellationToken);
            return membership is not null
                && LoginMembershipRule.IsUsable(membership.Active, membership.LinkPending)
                && membership.SecurityStamp == sessionStamp
                && CanSignIn(membership.Login, now);
        }

        if (!Guid.TryParse(principal.FindFirst(LoginIdClaim)?.Value, out var loginId))
        {
            return false;
        }

        var login = await loginReader.GetLoginSessionAsync(loginId, cancellationToken);
        return login is not null
            && login.SecurityStamp == sessionStamp
            && CanSignIn(login, now);
    }

    private static bool CanSignIn(LoginSessionVm login, DateTimeOffset now)
        => !login.ResetRequired && !LoginLockout.IsLocked(login.LockedUntil, now);
}

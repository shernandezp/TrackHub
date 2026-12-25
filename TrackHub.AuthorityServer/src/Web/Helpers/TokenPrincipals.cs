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
using OpenIddict.Server.AspNetCore;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Web.Helpers;

/// <summary>The principals a token is minted from, so the authorize and the token endpoint give every service one shape.</summary>
public static class TokenPrincipals
{
    // Optional request parameter that picks the account the token is issued for: a service client
    // with grants on several accounts, or a sign-in with a membership in several.
    public const string AccountIdParameter = TokenClaims.AccountId;

    public static Claim AccessTokenClaim(string type, string value)
        => new Claim(type, value).SetDestinations(OpenIddictConstants.Destinations.AccessToken);

    public static ClaimsPrincipal Of(IEnumerable<Claim> claims)
        => new(new ClaimsIdentity(claims, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme));

    public static ClaimsPrincipal ForStaff(string subject, string staffId, string staffCredentialId, string accountId, string securityStamp)
        => Of(
        [
            AccessTokenClaim(OpenIddictConstants.Claims.Subject, subject),
            AccessTokenClaim(TokenClaims.PrincipalType, TokenClaims.Staff),
            AccessTokenClaim(TokenClaims.StaffId, staffId),
            AccessTokenClaim(TokenClaims.StaffCredentialId, staffCredentialId),
            AccessTokenClaim(TokenClaims.AccountId, accountId),
            AccessTokenClaim(TokenClaims.ClientId, TokenClaims.StaffMobileClientId),
            AccessTokenClaim(SubjectValidity.SecurityStampClaim, securityStamp),
        ]);

    // One token names one membership: its user id is the subject and its stamp ends the token.
    public static ClaimsPrincipal ForUser(MembershipVm membership, Guid loginId)
    {
        var subject = membership.UserId.ToString();
        var claims = new List<Claim>
        {
            AccessTokenClaim(OpenIddictConstants.Claims.Subject, subject),
            AccessTokenClaim(TokenClaims.PrincipalType, TokenClaims.User),
            AccessTokenClaim(TokenClaims.UserId, subject),
            AccessTokenClaim(TokenClaims.AccountId, membership.AccountId.ToString()),
            AccessTokenClaim(SubjectValidity.LoginIdClaim, loginId.ToString()),
            AccessTokenClaim(SubjectValidity.SecurityStampClaim, membership.SecurityStamp.ToString()),
        };

        if (!string.IsNullOrEmpty(membership.Role))
        {
            claims.Add(AccessTokenClaim(ClaimTypes.Role, membership.Role));
        }

        return Of(claims);
    }

    public static Guid? RequestedAccountId(OpenIddictRequest request)
        => Guid.TryParse(request.GetParameter(AccountIdParameter)?.ToString(), out var accountId) ? accountId : null;

    /// <summary>Gives the principal the resources its scopes name.</summary>
    public static async Task SetResourcesAsync(HttpContext context, ClaimsPrincipal principal)
    {
        var scopeManager = context.RequestServices.GetRequiredService<IOpenIddictScopeManager>();
        principal.SetResources(await scopeManager.ListResourcesAsync(principal.GetScopes()).ToListAsync());
    }
}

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

namespace TrackHub.AuthorityServer.Web.Helpers;

/// <summary>
/// How long one sign-in lasts, however often it is used. The moment of the sign-in travels as the
/// standard <c>auth_time</c> claim through the cookie, the tokens and every renewal of either.
/// </summary>
public static class SessionLifetime
{
    public static readonly TimeSpan Maximum = TimeSpan.FromDays(30);

    /// <summary>Stamps the sign-in, unless the principal already carries one. True when it was stamped.</summary>
    public static bool Begin(ClaimsPrincipal principal, DateTimeOffset now)
    {
        if (SignedInAt(principal) is not null)
        {
            return false;
        }

        Stamp(principal, now);
        return true;
    }

    /// <summary>Gives <paramref name="next"/> the sign-in that <paramref name="current"/> came from.</summary>
    public static void Continue(ClaimsPrincipal current, ClaimsPrincipal next, DateTimeOffset now)
        => Stamp(next, SignedInAt(current) ?? now);

    public static bool HasEnded(ClaimsPrincipal principal, DateTimeOffset now)
        => SignedInAt(principal) is { } signedInAt && now - signedInAt >= Maximum;

    private static DateTimeOffset? SignedInAt(ClaimsPrincipal principal)
        => long.TryParse(principal.FindFirst(OpenIddictConstants.Claims.AuthenticationTime)?.Value, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    private static void Stamp(ClaimsPrincipal principal, DateTimeOffset signedInAt)
        => ((ClaimsIdentity)principal.Identity!).AddClaim(
            new Claim(OpenIddictConstants.Claims.AuthenticationTime, $"{signedInAt.ToUnixTimeSeconds()}", ClaimValueTypes.Integer64)
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken));
}

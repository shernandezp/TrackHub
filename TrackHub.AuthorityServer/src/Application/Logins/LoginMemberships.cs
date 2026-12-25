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

using Common.Domain.Logins;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Application.Logins;

public sealed class LoginMemberships(ILoginReader reader)
{
    /// <summary>The memberships a sign-in may mint a token for.</summary>
    public async Task<IReadOnlyList<MembershipVm>> ForSignInAsync(Guid loginId, CancellationToken cancellationToken)
        => [.. (await reader.GetMembershipsAsync(loginId, cancellationToken))
            .Where(m => m.AccountId != Guid.Empty && LoginMembershipRule.IsUsable(m.Active, m.LinkPending))
            .Select(m => new MembershipVm(m.UserId, m.AccountId, m.Role, m.RoleRank, m.SecurityStamp, m.Created))];
}
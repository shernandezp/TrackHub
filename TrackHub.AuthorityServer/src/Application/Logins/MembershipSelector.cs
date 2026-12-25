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

using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Application.Logins;

public static class MembershipSelector
{
    // A requested account the login cannot use falls back to the default: a stale stored choice
    // must not break sign-in.
    public static MembershipVm? Select(IReadOnlyCollection<MembershipVm> memberships, Guid? requestedAccountId)
        => memberships.FirstOrDefault(m => m.AccountId == requestedAccountId)
            ?? memberships
                .OrderBy(m => m.RoleRank ?? int.MaxValue)
                .ThenBy(m => m.Created)
                .ThenBy(m => m.UserId)
                .FirstOrDefault();
}

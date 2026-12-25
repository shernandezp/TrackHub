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

namespace TrackHub.AuthorityServer.Infrastructure.Readers;

/// <summary>The most privileged role of a user: the seeded hierarchy gives it the lowest id, which is also its rank.</summary>
internal readonly record struct RankedRole(int Rank, string Name);

internal static class UserRoleRanks
{
    public static async Task<IReadOnlyDictionary<Guid, RankedRole>> OfAsync(SecurityDbContext context, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var held = await context.UserRoles
            .AsNoTracking()
            .Where(ur => userIds.Contains(ur.UserId))
            .Join(context.Roles, ur => ur.RoleId, r => r.RoleId, (ur, r) => new { ur.UserId, r.RoleId, r.Name })
            .ToListAsync(cancellationToken);

        return held
            .GroupBy(role => role.UserId)
            .ToDictionary(roles => roles.Key, roles => roles.Select(role => new RankedRole(role.RoleId, role.Name)).MinBy(role => role.Rank));
    }
}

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

using Common.Domain.Helpers;
using Common.Domain.Logins;
using TrackHub.Security.Infrastructure.Interfaces;

namespace TrackHub.Security.Infrastructure.Readers;

public sealed class MembershipReader(IApplicationDbContext context) : IMembershipReader
{
    public async Task<MembershipLookupVm> FindAsync(Guid accountId, string emailAddress, CancellationToken cancellationToken)
    {
        var normalized = EmailAddresses.Normalize(emailAddress);
        var loginId = await context.Logins
            .Where(l => l.EmailAddress == normalized)
            .Select(l => (Guid?)l.LoginId)
            .FirstOrDefaultAsync(cancellationToken);
        if (loginId is null)
        {
            return default;
        }

        var membership = await context.Users
            .Where(u => u.LoginId == loginId && u.AccountId == accountId)
            .Select(u => new { u.UserId, u.LinkPending })
            .FirstOrDefaultAsync(cancellationToken);

        var states = await context.Users.Where(u => u.LoginId == loginId).Select(u => new { u.Active, u.LinkPending }).ToListAsync(cancellationToken);
        return new MembershipLookupVm(
            loginId, membership?.UserId, membership?.LinkPending ?? false, !states.Exists(m => LoginMembershipRule.IsUsable(m.Active, m.LinkPending)));
    }

    // The role is the most privileged one: the seeded hierarchy gives it the lowest id.
    public async Task<IReadOnlyCollection<MembershipVm>> GetUsableOfSameLoginAsync(Guid userId, CancellationToken cancellationToken)
    {
        var memberships = await context.Users
            .Where(u => context.Users.Any(caller => caller.UserId == userId && caller.LoginId == u.LoginId))
            .Select(u => new
            {
                u.AccountId,
                u.UserId,
                u.Active,
                u.LinkPending,
                Role = u.Roles.OrderBy(r => r.RoleId).Select(r => r.Name).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return [.. memberships
            .Where(m => LoginMembershipRule.IsUsable(m.Active, m.LinkPending))
            .OrderByDescending(m => m.UserId == userId)
            .ThenBy(m => m.AccountId)
            .Select(m => new MembershipVm(m.AccountId, m.UserId, m.Role))];
    }

    public async Task<IReadOnlyCollection<string>> GetUsernamesStartingWithAsync(Guid accountId, string prefix, CancellationToken cancellationToken)
        => await context.Users
            .Where(u => u.AccountId == accountId && u.Username.StartsWith(prefix))
            .Select(u => u.Username)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyCollection<PendingAccessCodeVm>> GetPendingAccessCodesAsync(Guid userId, CancellationToken cancellationToken)
        => await PendingMemberships.WaitingOnTheLoginOf(context, userId)
            .Select(u => new PendingAccessCodeVm(u.UserId, u.AccountId, u.LinkCodeHash!, u.LinkCodeExpiresAt))
            .ToListAsync(cancellationToken);

    public Task<bool> IsLoginSharedAsync(Guid userId, CancellationToken cancellationToken)
        => context.Users.AnyAsync(
            u => u.UserId == userId && context.Users.Any(other => other.LoginId == u.LoginId && other.AccountId != u.AccountId),
            cancellationToken);
}

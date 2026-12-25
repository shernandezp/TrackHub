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
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Infrastructure.Readers;

public sealed class LoginReader(SecurityDbContext context) : ILoginReader
{
    public async Task<LoginCredentialVm?> GetCredentialAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var normalized = EmailAddresses.Normalize(emailAddress);
        return await context.Logins
            .AsNoTracking()
            .Where(l => l.EmailAddress == normalized)
            .Select(l => new LoginCredentialVm(l.LoginId, l.Password, l.ResetRequired, l.LoginAttempts, l.LockedUntil, l.SecurityStamp))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<LoginSessionVm?> GetLoginSessionAsync(Guid loginId, CancellationToken cancellationToken)
        => await context.Logins
            .AsNoTracking()
            .Where(l => l.LoginId == loginId)
            .Select(l => new LoginSessionVm(l.ResetRequired, l.LockedUntil, l.SecurityStamp))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<MembershipSessionVm?> GetMembershipSessionAsync(Guid userId, CancellationToken cancellationToken)
        => await context.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new MembershipSessionVm(
                u.Active,
                u.LinkPending,
                u.SecurityStamp,
                new LoginSessionVm(u.Login.ResetRequired, u.Login.LockedUntil, u.Login.SecurityStamp)))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<MembershipStateVm>> GetMembershipsAsync(Guid loginId, CancellationToken cancellationToken)
    {
        var memberships = await context.Users
            .AsNoTracking()
            .Where(u => u.LoginId == loginId)
            .Select(u => new { u.UserId, u.AccountId, u.SecurityStamp, u.Created, u.Active, u.LinkPending })
            .ToListAsync(cancellationToken);
        var roles = await UserRoleRanks.OfAsync(context, [.. memberships.Select(u => u.UserId)], cancellationToken);

        return [.. memberships.Select(u =>
        {
            RankedRole? role = roles.TryGetValue(u.UserId, out var held) ? held : null;
            return new MembershipStateVm(u.UserId, u.AccountId, role?.Name, role?.Rank, u.SecurityStamp, u.Created, u.Active, u.LinkPending);
        })];
    }
}

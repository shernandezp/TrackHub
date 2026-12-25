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

using Common.Application.Interfaces;
using Common.Domain.Extensions;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure.Interfaces;
using TrackHub.Security.Infrastructure.Readers;

namespace TrackHub.Security.Infrastructure.Writers;

public sealed class MembershipWriter(IApplicationDbContext context, ICurrentPrincipal principal)
    : AccountScopedDataAccess(context, principal), IMembershipWriter
{
    public async Task<Guid> CreateWithLoginAsync(NewMembershipDto membership, string temporaryPassword, CancellationToken cancellationToken)
    {
        var login = new Login(membership.EmailAddress, temporaryPassword.HashPassword(), resetRequired: true);
        var user = await AddMembershipAsync(membership, login, cancellationToken);

        await Context.SaveChangesAsync(cancellationToken);
        return user.UserId;
    }

    public async Task<Guid> CreateLinkedAsync(NewMembershipDto membership, Guid loginId, string temporaryPassword, CancellationToken cancellationToken)
    {
        var login = await LoginWithMembershipsAsync(loginId, cancellationToken);
        var user = await AddMembershipAsync(membership, login, cancellationToken);
        login.ResetByAdministrator(temporaryPassword.HashPassword(), membership.AccountId);
        await Context.SaveChangesAsync(cancellationToken);
        return user.UserId;
    }

    public async Task LinkAsync(Guid userId, string temporaryPassword, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userId, cancellationToken);
        var login = await LoginWithMembershipsAsync(user.LoginId, cancellationToken);

        login.ResetByAdministrator(temporaryPassword.HashPassword(), user.AccountId);
        login.Memberships.Single(m => m.UserId == userId).RedeemAccessCode();
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> CreatePendingAsync(NewMembershipDto membership, Guid loginId, AccessCodeDto accessCode, CancellationToken cancellationToken)
    {
        var login = await Context.Logins.AsTracking().FirstAsync(l => l.LoginId == loginId, cancellationToken);
        var user = await AddMembershipAsync(membership, login, cancellationToken);
        user.IssueAccessCode(accessCode.Hash, accessCode.ExpiresAt);

        await Context.SaveChangesAsync(cancellationToken);
        return user.UserId;
    }

    public async Task<bool> EnsureRoleAsync(Guid userId, int roleId, CancellationToken cancellationToken)
    {
        if (await Context.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId, cancellationToken))
        {
            return false;
        }

        await RequireUserForChangeAsync(userId, cancellationToken);
        await RequireRoleAsync(roleId, cancellationToken);
        await Context.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = roleId }, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task IssueAccessCodeAsync(Guid userId, AccessCodeDto accessCode, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userId, cancellationToken);

        Context.Users.Attach(user);
        user.IssueAccessCode(accessCode.Hash, accessCode.ExpiresAt);
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task RedeemAccessCodeAsync(Guid callerUserId, Guid pendingUserId, CancellationToken cancellationToken)
    {
        var membership = await PendingMemberships.WaitingOnTheLoginOf(Context, callerUserId)
            .AsTracking()
            .FirstOrDefaultAsync(u => u.UserId == pendingUserId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), pendingUserId.ToString());

        membership.RedeemAccessCode();
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordAccessCodeFailureAsync(Guid callerUserId, CancellationToken cancellationToken)
    {
        var waiting = await PendingMemberships.WaitingOnTheLoginOf(Context, callerUserId).AsTracking().ToListAsync(cancellationToken);
        waiting.ForEach(membership => membership.RecordAccessCodeFailure());
        await Context.SaveChangesAsync(cancellationToken);
    }

    private async Task<User> AddMembershipAsync(NewMembershipDto membership, Login login, CancellationToken cancellationToken)
    {
        await RequireAccountAccessAsync(membership.AccountId, cancellationToken);
        await RequireRoleAsync(membership.RoleId, cancellationToken);

        var user = new User(membership.Username, membership.FirstName, null, membership.LastName, null, null, true, membership.AccountId)
        {
            Login = login
        };

        await Context.Users.AddAsync(user, cancellationToken);
        await Context.UserRoles.AddAsync(new UserRole { UserId = user.UserId, RoleId = membership.RoleId }, cancellationToken);
        return user;
    }

    private async Task RequireRoleAsync(int roleId, CancellationToken cancellationToken)
    {
        if (!await Context.Roles.AnyAsync(r => r.RoleId == roleId, cancellationToken))
        {
            throw new NotFoundException(nameof(Role), roleId.ToString());
        }

        await RequireGrantableRoleAsync(roleId, cancellationToken);
    }
}

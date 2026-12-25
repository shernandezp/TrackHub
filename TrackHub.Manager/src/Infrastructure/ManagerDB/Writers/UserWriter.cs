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

using Common.Application.Exceptions;
using Common.Application.Interfaces;
using Common.Domain.Constants;
using TrackHub.Manager.Infrastructure.Entities;
using TrackHub.Manager.Infrastructure.Interfaces;

namespace TrackHub.Manager.Infrastructure.ManagerDB.Writers;

// Writer for the user REPLICA rows Security forwards here (UserCreated/UserUpdated/UserDeleted).
// Every mutation checks the row's owning account against the caller with SECURITY-PARITY policy:
// same account, a global service identity, or the platform Administrator (who provisions and
// maintains tenant users cross-account through Security, whose own writers apply the same
// Administrator bypass). This is the enforcement point the scope markers on the user replica
// commands cite. Deliberately NOT the shared AccountScopedDataAccess rule: support grants do not
// extend to identity replication, and the Administrator bypass exists here only to keep the
// replica in lockstep with what Security already allowed.
public sealed class UserWriter(IApplicationDbContext context, ICurrentPrincipal principal) : IUserWriter
{
    private void RequireReplicaAccess(Guid accountId)
    {
        if ((principal.PrincipalType == PrincipalType.ServiceClient && !principal.AccountId.HasValue)
            || principal.AccountId == accountId
            || string.Equals(principal.Role, Roles.Administrator, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new ForbiddenAccessException($"Insufficient permissions. Required account access: {accountId}.");
    }

    public async Task<UserVm> CreateUserAsync(UserDto userDto, CancellationToken cancellationToken)
    {
        RequireReplicaAccess(userDto.AccountId);

        // Security repeats a message whose answer was lost, so a row that is already here is brought up to date.
        var user = await context.Users.AsTracking().FirstOrDefaultAsync(u => u.UserId == userDto.UserId, cancellationToken);
        var previous = user is null ? null : Describe(user);
        if (user is null)
        {
            user = new User(userDto.UserId, userDto.Username, userDto.Active, userDto.AccountId);
            context.Users.Add(user);
        }
        else
        {
            RequireReplicaAccess(user.AccountId);
            user.Username = userDto.Username;
            user.Active = userDto.Active;
        }

        user.Role = userDto.Role;
        if (!await context.UserSettings.AnyAsync(s => s.UserId == userDto.UserId, cancellationToken))
        {
            context.UserSettings.Add(new UserSettings(userDto.UserId));
        }

        AddAuditEvent(user.AccountId, "CreateUserReplica", $"{user.UserId}", previous, Describe(user));
        await context.SaveChangesAsync(cancellationToken);

        return new UserVm(
            user.UserId,
            user.Username,
            user.Active,
            user.AccountId);
    }

    public async Task UpdateUserAsync(UpdateUserDto userDto, CancellationToken cancellationToken)
    {
        var user = await context.Users.FindAsync([userDto.UserId], cancellationToken);
        if (user is null)
        {
            // Users created before the replica outbox existed have no row yet; an update that names
            // the account carries everything the replica needs.
            if (userDto.AccountId is not { } accountId)
            {
                throw new NotFoundException(nameof(User), $"{userDto.UserId}");
            }

            await CreateUserAsync(new UserDto(userDto.UserId, userDto.Username, userDto.Active, accountId, userDto.Role), cancellationToken);
            return;
        }

        RequireReplicaAccess(user.AccountId);

        context.Users.Attach(user);

        var previous = Describe(user);
        user.Username = userDto.Username;
        user.Active = userDto.Active;
        user.Role = userDto.Role;

        AddAuditEvent(user.AccountId, "UpdateUserReplica", $"{user.UserId}", previous,
            Describe(user));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await context.Users.AsTracking().FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
        if (user is null)
        {
            return;
        }

        RequireReplicaAccess(user.AccountId);

        context.UserSettings.RemoveRange(await context.UserSettings.AsTracking().Where(s => s.UserId == userId).ToListAsync(cancellationToken));
        AddAuditEvent(user.AccountId, "DeleteUserReplica", $"{user.UserId}",
            Describe(user), null);
        context.Users.Remove(user);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string Describe(User user)
        => $$"""{"username":{{AuditJson.Quote(user.Username)}},"active":{{user.Active.ToString().ToLowerInvariant()}}}""";

    private void AddAuditEvent(Guid accountId, string action, string userId, string? oldValuesJson, string? newValuesJson)
        => context.AuditEvents.Add(AuditTrail.Create(principal, accountId, action, "User", userId, oldValuesJson, newValuesJson));
}

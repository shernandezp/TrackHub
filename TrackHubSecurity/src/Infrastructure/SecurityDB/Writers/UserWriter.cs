// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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
using Common.Domain.Extensions;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure.Interfaces;

namespace TrackHub.Security.Infrastructure.Writers;

// Every by-id mutation loads the row first and checks its owning account against the caller
// (RequireAccountAccess) — the enforcement point the [AccountScopeEnforcedInHandler] markers on
// the user commands cite.
public sealed class UserWriter(IApplicationDbContext context, ICurrentPrincipal principal)
    : AccountScopedDataAccess(context, principal), IUserWriter
{
    public async Task<UserVm> CreateUserAsync(CreateUserDto userDto, Guid accountId, CancellationToken cancellationToken)
    {
        await RequireAccountAccessAsync(accountId, cancellationToken);

        // The administrator typed this password, so the person replaces it before using it.
        var login = new Login(userDto.EmailAddress, userDto.Password.HashPassword(), resetRequired: true);
        var user = new User(
            userDto.Username,
            userDto.FirstName,
            userDto.SecondName,
            userDto.LastName,
            userDto.SecondSurname,
            userDto.DOB,
            userDto.Active,
            accountId,
            userDto.IntegrationUser)
        {
            Login = login
        };

        await Context.Users.AddAsync(user, cancellationToken);

        await Context.SaveChangesAsync(cancellationToken);

        return new UserVm(
            user.UserId,
            user.Username,
            login.EmailAddress,
            user.FirstName,
            user.SecondName,
            user.LastName,
            user.SecondSurname,
            user.DOB,
            login.LoginAttempts,
            login.LockedUntil,
            user.AccountId,
            user.Active,
            user.IntegrationUser,
            [],
            []);
    }

    public async Task UpdateUserAsync(UpdateUserDto userDto, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userDto.UserId, cancellationToken);

        Context.Users.Attach(user);

        // The address is the login's.
        var login = await Context.Logins.AsTracking().FirstAsync(l => l.LoginId == user.LoginId, cancellationToken);
        login.EmailAddress = userDto.EmailAddress;

        user.Username = userDto.Username;
        user.FirstName = userDto.FirstName;
        user.SecondName = userDto.SecondName;
        user.LastName = userDto.LastName;
        user.SecondSurname = userDto.SecondSurname;
        user.DOB = userDto.DOB;
        if (user.Active && !userDto.Active)
        {
            user.SecurityStamp = Guid.NewGuid();
        }
        user.Active = userDto.Active;
        user.IntegrationUser = userDto.IntegrationUser;

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateUserAsync(UpdateCurrentUserDto userDto, Guid userId, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userId, cancellationToken);

        Context.Users.Attach(user);

        user.FirstName = userDto.FirstName;
        user.SecondName = userDto.SecondName;
        user.LastName = userDto.LastName;
        user.SecondSurname = userDto.SecondSurname;
        user.DOB = userDto.DOB;

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task ChangeOwnPasswordAsync(UserPasswordDto userPasswordDto, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userPasswordDto.UserId, cancellationToken);
        var login = await LoginWithMembershipsAsync(user.LoginId, cancellationToken);

        // A self-service change proves knowledge of the existing password, so a live access token
        // or an unattended session cannot take the account over permanently.
        if (string.IsNullOrEmpty(userPasswordDto.CurrentPassword)
            || !login.Password.VerifyHashedPassword(userPasswordDto.CurrentPassword))
        {
            throw new ForbiddenAccessException("The current password is incorrect.");
        }

        login.ChangePassword(userPasswordDto.Password.HashPassword());
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetPasswordAsync(UserPasswordDto userPasswordDto, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userPasswordDto.UserId, cancellationToken);
        var login = await LoginWithMembershipsAsync(user.LoginId, cancellationToken);

        login.ResetByAdministrator(userPasswordDto.Password.HashPassword(), user.AccountId);
        await Context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Clears an account lockout: resets the rolling failed-attempt counter and any timed lock so the
    /// user can sign in immediately. Mirrors the reset the AuthorityServer performs on a successful login.
    /// </summary>
    public async Task UnlockUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userId, cancellationToken);

        var login = await LoginWithMembershipsAsync(user.LoginId, cancellationToken);
        login.ClearLockout();

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await RequireUserForChangeAsync(userId, cancellationToken);

        Context.Users.Attach(user);
        Context.Users.Remove(user);

        // A login with no membership left opens nothing, so it goes with its last one.
        if (!await Context.Users.AnyAsync(u => u.LoginId == user.LoginId && u.UserId != userId, cancellationToken))
        {
            Context.Logins.Remove(await Context.Logins.AsTracking().FirstAsync(l => l.LoginId == user.LoginId, cancellationToken));
        }

        await Context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Login> LoginWithMembershipsAsync(Guid loginId, CancellationToken cancellationToken)
        => await Context.Logins
            .AsTracking()
            .Include(l => l.Memberships)
            .FirstAsync(l => l.LoginId == loginId, cancellationToken);
}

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

using Common.Domain.Extensions;
using Common.Domain.Logins;

namespace TrackHub.Security.Application.Logins;

public sealed class LoginPasswordService(ILoginPasswordStore store) : ILoginPasswordService
{
    public async Task<bool> ReplaceTemporaryPasswordAsync(string emailAddress, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var login = await store.FindAsync(emailAddress, cancellationToken);
        if (login is null || LoginLockout.IsLocked(login.LockedUntil, now))
        {
            PasswordTiming.SpendOn(currentPassword);
            return false;
        }

        if (!login.PasswordHash.VerifyHashedPassword(currentPassword))
        {
            var (loginAttempts, lockedUntil) = LoginLockout.AfterFailure(login.LoginAttempts, login.LockedUntil, now);
            await store.RecordFailureAsync(login.LoginId, loginAttempts, lockedUntil, cancellationToken);
            return false;
        }

        if (!login.ResetRequired)
        {
            return false;
        }

        await store.CompleteResetAsync(login.LoginId, newPassword.HashPassword(), cancellationToken);
        return true;
    }
}

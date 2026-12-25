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

namespace TrackHub.Security.Infrastructure.Entities;

// The password transitions need Memberships loaded: each one ends every membership's sessions.
public sealed class Login(string emailAddress, string password, bool resetRequired) : BaseAuditableEntity
{
    public Guid LoginId { get; private set; } = Guid.NewGuid();
    public string EmailAddress { get; set => field = EmailAddresses.Normalize(value); } = EmailAddresses.Normalize(emailAddress);
    public string Password { get; set; } = password;
    public bool ResetRequired { get; set; } = resetRequired;
    public int LoginAttempts { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();
    public ICollection<User> Memberships { get; } = [];

    public void ChangePassword(string passwordHash)
    {
        Password = passwordHash;
        SecurityStamp = Guid.NewGuid();
        foreach (var membership in Memberships)
        {
            membership.SecurityStamp = Guid.NewGuid();
        }
    }

    // The password is now known to an administrator of one account, so every other account's
    // membership waits for a new access code from its own administrator.
    public void ResetByAdministrator(string passwordHash, Guid administratorAccountId)
    {
        ChangePassword(passwordHash);
        ResetRequired = true;
        ClearLockout();
        foreach (var membership in Memberships.Where(m => m.AccountId != administratorAccountId))
        {
            membership.LinkPending = true;
            membership.ClearAccessCode();
        }
    }

    public void CompleteReset(string passwordHash)
    {
        ChangePassword(passwordHash);
        ResetRequired = false;
        ClearLockout();
    }

    public void ClearLockout()
    {
        LoginAttempts = 0;
        LockedUntil = null;
    }
}

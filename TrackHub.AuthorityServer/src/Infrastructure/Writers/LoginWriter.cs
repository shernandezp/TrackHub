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

using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Infrastructure.Entities;

namespace TrackHub.AuthorityServer.Infrastructure.Writers;

public sealed class LoginWriter(SecurityDbContext context) : ILoginWriter
{
    public Task RecordLoginFailureAsync(Guid loginId, int loginAttempts, DateTimeOffset? lockedUntil, CancellationToken cancellationToken)
        => SetLockoutAsync(loginId, loginAttempts, lockedUntil, cancellationToken);

    public Task RecordLoginSuccessAsync(Guid loginId, CancellationToken cancellationToken)
        => SetLockoutAsync(loginId, 0, null, cancellationToken);

    private async Task SetLockoutAsync(Guid loginId, int loginAttempts, DateTimeOffset? lockedUntil, CancellationToken cancellationToken)
    {
        var login = await context.Logins.FindAsync([loginId], cancellationToken)
            ?? throw new NotFoundException(nameof(Login), $"{loginId}");

        login.LoginAttempts = loginAttempts;
        login.LockedUntil = lockedUntil;

        await context.SaveChangesAsync(cancellationToken);
    }
}

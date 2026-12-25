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

using TrackHub.AuthorityServer.Infrastructure.Entities;
using Common.Infrastructure;
using Common.Domain.Logins;
using TrackHub.AuthorityServer.Domain.Interfaces;

namespace TrackHub.AuthorityServer.Infrastructure.Writers;

public sealed class StaffCredentialWriter(SecurityDbContext context) : IStaffCredentialWriter
{
    public Task RecordStaffCredentialLoginSuccessAsync(Guid staffCredentialId, CancellationToken cancellationToken)
        => SaveAsync(staffCredentialId, credential =>
        {
            credential.FailedAttempts = 0;
            credential.LockedUntil = null;
            credential.LastLoginAt = DateTimeOffset.UtcNow;
        }, cancellationToken);

    public Task RecordStaffCredentialLoginFailureAsync(Guid staffCredentialId, DateTimeOffset now, CancellationToken cancellationToken)
        => SaveAsync(staffCredentialId, credential =>
            (credential.FailedAttempts, credential.LockedUntil) = LoginLockout.AfterFailure(credential.FailedAttempts, credential.LockedUntil, now), cancellationToken);

    private async Task SaveAsync(Guid staffCredentialId, Action<StaffCredential> change, CancellationToken cancellationToken)
    {
        var credential = await context.StaffCredentials.FirstAsync(x => x.StaffCredentialId == staffCredentialId, cancellationToken);
        await ConcurrentSave.OnLatestAsync(async () =>
        {
            change(credential);
            credential.LastModified = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }
}

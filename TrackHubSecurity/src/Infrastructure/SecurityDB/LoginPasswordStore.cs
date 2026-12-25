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

using Common.Infrastructure;
using Common.Domain.Logins;
using Common.Application.Interfaces;
using Common.Domain.Helpers;
using System.Text.Json;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure.Interfaces;

namespace TrackHub.Security.Infrastructure;

public sealed class LoginPasswordStore(IApplicationDbContext context, IOutboxSignal signal) : ILoginPasswordStore
{
    public async Task<LoginPasswordVm?> FindAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var normalized = EmailAddresses.Normalize(emailAddress);
        return await context.Logins
            .Where(l => l.EmailAddress == normalized)
            .Select(l => new LoginPasswordVm(l.LoginId, l.Password, l.ResetRequired, l.LoginAttempts, l.LockedUntil))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task RecordFailureAsync(Guid loginId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var login = await context.Logins.AsTracking().FirstAsync(l => l.LoginId == loginId, cancellationToken);
        await ConcurrentSave.OnLatestAsync(async () =>
        {
            (login.LoginAttempts, login.LockedUntil) = LoginLockout.AfterFailure(login.LoginAttempts, login.LockedUntil, now);
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public async Task CompleteResetAsync(Guid loginId, string passwordHash, CancellationToken cancellationToken)
    {
        var login = await context.Logins
            .AsTracking()
            .Include(l => l.Memberships)
            .FirstAsync(l => l.LoginId == loginId, cancellationToken);

        login.CompleteReset(passwordHash);
        context.OutboxMessages.AddRange(login.Memberships.Select(AuditSavedWithThePassword));
        await context.SaveChangesAsync(cancellationToken);
        signal.MessageEnqueued();
    }

    private static OutboxMessage AuditSavedWithThePassword(User membership)
        => new(OutboxMessageTypes.AuditEvent, JsonSerializer.Serialize(PasswordChanged(membership)), null);

    private static SecurityAuditEventDto PasswordChanged(User membership)
        => new(
            membership.AccountId,
            nameof(PrincipalType.User),
            membership.UserId.ToString(),
            LoginAuditActions.UserPasswordChanged,
            LoginAuditActions.UserResource,
            membership.UserId.ToString(),
            null,
            null,
            null);
}

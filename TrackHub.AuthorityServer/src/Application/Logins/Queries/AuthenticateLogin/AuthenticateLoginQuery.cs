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

using System.Security.Authentication;
using Common.Domain.Extensions;
using Common.Domain.Logins;
using Microsoft.Extensions.Logging;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;

namespace TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;

public readonly record struct AuthenticateLoginQuery(string EmailAddress, string Password) : IRequest<AuthenticatedLoginVm>;

public class AuthenticateLoginQueryHandler(
    ILoginReader reader,
    ILoginWriter writer,
    LoginMemberships loginMemberships,
    ILogger<AuthenticateLoginQueryHandler> logger) : IRequestHandler<AuthenticateLoginQuery, AuthenticatedLoginVm>
{
    public async Task<AuthenticatedLoginVm> Handle(AuthenticateLoginQuery request, CancellationToken cancellationToken)
    {
        var login = await reader.GetCredentialAsync(request.EmailAddress, cancellationToken);

        if (login is null)
        {
            PasswordTiming.SpendOn(request.Password);
            logger.LogInformation("Login rejected: no login matches the supplied address.");
            throw new AuthenticationException(LoginRejections.Credentials);
        }

        var now = DateTimeOffset.UtcNow;

        // A locked login counts nothing: counting during the lock would let a guesser extend it.
        if (LoginLockout.IsLocked(login.LockedUntil, now))
        {
            PasswordTiming.SpendOn(request.Password);
            logger.LogInformation("Login rejected: {LoginId} is locked until {LockedUntil}.", login.LoginId, login.LockedUntil);
            throw new AuthenticationException(LoginRejections.Credentials);
        }

        if (!login.Password.VerifyHashedPassword(request.Password))
        {
            var (attempts, lockedUntil) = LoginLockout.AfterFailure(login.LoginAttempts, login.LockedUntil, now);
            await writer.RecordLoginFailureAsync(login.LoginId, attempts, lockedUntil, cancellationToken);
            logger.LogInformation("Login rejected: wrong password for {LoginId}.", login.LoginId);
            throw new AuthenticationException(LoginRejections.Credentials);
        }

        // From here the caller has proven the password, so the reason for a refusal is disclosed.
        if (login.ResetRequired)
        {
            throw new AuthenticationException(LoginRejections.PasswordChangeRequired);
        }

        var memberships = await loginMemberships.ForSignInAsync(login.LoginId, cancellationToken);
        if (memberships.Count == 0)
        {
            throw new AuthenticationException(LoginRejections.Inactive);
        }

        await writer.RecordLoginSuccessAsync(login.LoginId, cancellationToken);
        return new AuthenticatedLoginVm(login.LoginId, login.SecurityStamp, memberships);
    }
}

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
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Application.Logins;
using TrackHub.Security.Domain.Constants;

namespace TrackHub.Security.Application.Users.Commands.Update;
[Authorize(Resource = Resources.Users, Action = Actions.Custom)]
// Enforcement: the handler allows self or a same-account manager (UserReader.IsManagerAsync), and
// UserWriter additionally calls RequireAccountAccess on the loaded row.
[AccountScopeEnforcedInHandler]
public readonly record struct UpdatePasswordCommand(UserPasswordDto User) : IRequest;
public class UpdatePasswordCommandHandler(IUserWriter writer, IUserReader reader, IMembershipReader memberships, IUser user, IPublisher publisher, ICurrentPrincipal principal) : IRequestHandler<UpdatePasswordCommand>
{
    private Guid UserId { get; } = Guid.TryParse(user.Id, out var userId) ? userId : throw new UnauthorizedAccessException();

    public async Task Handle(UpdatePasswordCommand request, CancellationToken cancellationToken)
    {
        // One writer call per case, and no reset through a membership that waits for its access code.
        if (request.User.UserId == UserId)
        {
            await writer.ChangeOwnPasswordAsync(request.User, cancellationToken);
        }
        else if (await reader.IsManagerAsync(request.User.UserId, UserId, cancellationToken))
        {
            var target = await reader.GetUserAsync(request.User.UserId, cancellationToken);
            PendingAccess.Refuse(target);
            // A reset suspends the person's access to every other account, which an account they have left must not do.
            if (!target.Active && await memberships.IsLoginSharedAsync(target.UserId, cancellationToken))
            {
                throw ConflictException.WithCode(LoginErrorCodes.LoginShared);
            }

            await writer.ResetPasswordAsync(request.User, cancellationToken);
        }
        else
        {
            throw new UnauthorizedAccessException();
        }

        await publisher.Publish(SecurityAudit.Event(principal, LoginAuditActions.UserPasswordChanged, LoginAuditActions.UserResource, request.User.UserId.ToString(), principal.AccountId), cancellationToken);
    }
}

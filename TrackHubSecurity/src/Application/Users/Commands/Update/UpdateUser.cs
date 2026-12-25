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

using TrackHub.Security.Application.Outbox;
using Common.Application.Exceptions;
using Common.Application.Interfaces;
using Common.Domain.Helpers;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Application.Users.Events;
using TrackHub.Security.Domain.Constants;

namespace TrackHub.Security.Application.Users.Commands.Update;

[Authorize(Resource = Resources.Users, Action = Actions.Edit)]
// Enforcement: UserWriter.UpdateUserAsync loads the row and calls RequireAccountAccess on its
// owning account before mutating it.
[AccountScopeEnforcedInHandler]
[SavedWithItsMessages]
public readonly record struct UpdateUserCommand(UpdateUserDto User) : IRequest;
public class UpdateUserCommandHandler(IUserWriter writer, IUserReader reader, IMembershipReader memberships, IPublisher publisher, ICurrentPrincipal principal) : IRequestHandler<UpdateUserCommand>
{

    public async Task Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        // An address shared with another account is not this account's to change.
        var stored = await reader.GetUserAsync(request.User.UserId, cancellationToken);
        if (stored.EmailAddress != EmailAddresses.Normalize(request.User.EmailAddress)
            && await memberships.IsLoginSharedAsync(request.User.UserId, cancellationToken))
        {
            throw ConflictException.WithCode(LoginErrorCodes.LoginShared);
        }

        await writer.UpdateUserAsync(request.User, cancellationToken);
        var user = new UpdateUserShrankDto(request.User.UserId, request.User.Username, request.User.Active, UserUpdated.EffectiveRole(stored.Roles), stored.AccountId);

        await publisher.Publish(new UserUpdated.Notification(request.User.UserId, user), cancellationToken);
        await publisher.Publish(SecurityAudit.Event(principal, "UpdateUser", "User", request.User.UserId.ToString(), principal.AccountId), cancellationToken);
    }
}

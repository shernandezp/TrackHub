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

using TrackHub.Security.Application.Outbox;
using Common.Application.Interfaces;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Application.Users.Events;
using TrackHub.Security.Domain.Constants;

namespace TrackHub.Security.Application.Logins.Commands;

[Authorize(Resource = Resources.Users, Action = Actions.Write, PrincipalTypes = "User")]
// Enforcement: the account is the caller's own, MembershipWriter checks it with
// RequireAccountAccess and the role with RequireGrantableRoleAsync.
[AccountScopeEnforcedInHandler]
[SavedWithItsMessages]
public readonly record struct AddUserCommand(string EmailAddress, string FirstName, string LastName, int RoleId) : IRequest<AddedUserVm>;

public class AddUserCommandHandler(
    IMembershipReader reader,
    IMembershipWriter writer,
    IUserReader userReader,
    IPublisher publisher,
    ICurrentPrincipal principal) : IRequestHandler<AddUserCommand, AddedUserVm>
{
    public async Task<AddedUserVm> Handle(AddUserCommand request, CancellationToken cancellationToken)
    {
        var accountId = principal.AccountId ?? throw new UnauthorizedAccessException();
        var existing = await reader.FindAsync(accountId, request.EmailAddress, cancellationToken);

        var added = existing switch
        {
            { UserId: { } userId } => await AlreadyHereAsync(userId, existing, request.RoleId, cancellationToken),
            // A code is redeemed after signing in, which a login that opens nothing cannot do.
            { LoginId: { } loginId, OpensNothing: true } => await LinkedAsync(await NewMembershipAsync(accountId, request, cancellationToken), loginId, cancellationToken),
            { LoginId: { } loginId } => await PendingAsync(await NewMembershipAsync(accountId, request, cancellationToken), loginId, cancellationToken),
            _ => await WithNewLoginAsync(await NewMembershipAsync(accountId, request, cancellationToken), cancellationToken)
        };

        var user = await userReader.GetUserAsync(added.UserId, cancellationToken);
        await MirrorAsync(user, isNew: existing.UserId is null, cancellationToken);
        if (WhatWasDone(existing) is { } action)
        {
            await publisher.Publish(SecurityAudit.Event(principal, action, LoginAuditActions.UserResource, user.UserId.ToString(), accountId, null, user.Username), cancellationToken);
        }

        return added;
    }

    private static string? WhatWasDone(MembershipLookupVm existing) => existing switch
    {
        { UserId: null } => LoginAuditActions.UserAdded,
        { LinkPending: true, OpensNothing: true } => LoginAuditActions.AccessCodeRedeemed,
        { LinkPending: true } => LoginAuditActions.AccessCodeIssued,
        _ => null,
    };

    private async Task<NewMembershipDto> NewMembershipAsync(Guid accountId, AddUserCommand request, CancellationToken cancellationToken)
    {
        var wanted = Usernames.FromEmailAddress(request.EmailAddress);
        var taken = await reader.GetUsernamesStartingWithAsync(accountId, wanted, cancellationToken);
        return new NewMembershipDto(accountId, request.EmailAddress, Usernames.FirstFree(wanted, taken), request.FirstName, request.LastName, request.RoleId);
    }

    private async Task<AddedUserVm> WithNewLoginAsync(NewMembershipDto membership, CancellationToken cancellationToken)
    {
        var temporaryPassword = PasswordPolicy.Generate();
        var userId = await writer.CreateWithLoginAsync(membership, temporaryPassword, cancellationToken);
        return new AddedUserVm(userId, temporaryPassword, null);
    }

    private async Task<AddedUserVm> LinkedAsync(NewMembershipDto membership, Guid loginId, CancellationToken cancellationToken)
    {
        var temporaryPassword = PasswordPolicy.Generate();
        return new AddedUserVm(await writer.CreateLinkedAsync(membership, loginId, temporaryPassword, cancellationToken), temporaryPassword, null);
    }

    private async Task<AddedUserVm> PendingAsync(NewMembershipDto membership, Guid loginId, CancellationToken cancellationToken)
    {
        var (code, stored) = AccessCodes.New(DateTimeOffset.UtcNow);
        return new AddedUserVm(await writer.CreatePendingAsync(membership, loginId, stored, cancellationToken), null, code);
    }

    private async Task<AddedUserVm> AlreadyHereAsync(Guid userId, MembershipLookupVm existing, int roleId, CancellationToken cancellationToken)
    {
        if (await writer.EnsureRoleAsync(userId, roleId, cancellationToken))
        {
            await publisher.Publish(
                SecurityAudit.Event(principal, LoginAuditActions.UserRoleAssigned, LoginAuditActions.UserRoleResource, $"{userId}:{roleId}", principal.AccountId),
                cancellationToken);
        }

        if (existing is { LinkPending: true, OpensNothing: true })
        {
            var temporaryPassword = PasswordPolicy.Generate();
            await writer.LinkAsync(userId, temporaryPassword, cancellationToken);
            return new AddedUserVm(userId, temporaryPassword, null);
        }

        return new AddedUserVm(userId, null, existing.LinkPending ? await AccessCodes.ReissueAsync(writer, userId, cancellationToken) : null);
    }

    private Task MirrorAsync(UserVm user, bool isNew, CancellationToken cancellationToken)
        => isNew
            ? publisher.Publish(new UserCreated.Notification(new UserShrankDto(user.UserId, user.Username, user.AccountId, user.Active, UserUpdated.EffectiveRole(user.Roles))), cancellationToken)
            : publisher.Publish(UserUpdated.Mirror(user), cancellationToken);
}

public sealed class AddUserCommandValidator : AbstractValidator<AddUserCommand>
{
    public AddUserCommandValidator()
    {
        RuleFor(v => v.EmailAddress)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(ColumnMetadata.DefaultEmailLength);

        RuleFor(v => v.FirstName).NotEmpty();
        RuleFor(v => v.LastName).NotEmpty();
        RuleFor(v => v.RoleId).GreaterThan(0);
    }
}

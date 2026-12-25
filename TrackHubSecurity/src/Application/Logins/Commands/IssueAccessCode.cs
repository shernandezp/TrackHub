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

using Common.Application.Interfaces;
using Common.Application.Exceptions;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Domain.Constants;

namespace TrackHub.Security.Application.Logins.Commands;

[Authorize(Resource = Resources.Users, Action = Actions.Write, PrincipalTypes = "User")]
// Enforcement: UserReader.GetUserAsync and MembershipWriter.IssueAccessCodeAsync both check the
// membership's owning account against the caller.
[AccountScopeEnforcedInHandler]
public readonly record struct IssueAccessCodeCommand(Guid UserId) : IRequest<string>;

public class IssueAccessCodeCommandHandler(IMembershipWriter writer, IUserReader reader, IPublisher publisher, ICurrentPrincipal principal)
    : IRequestHandler<IssueAccessCodeCommand, string>
{
    public async Task<string> Handle(IssueAccessCodeCommand request, CancellationToken cancellationToken)
    {
        if (!(await reader.GetUserAsync(request.UserId, cancellationToken)).LinkPending)
        {
            throw ConflictException.WithCode(LoginErrorCodes.AccessNotPending);
        }

        var code = await AccessCodes.ReissueAsync(writer, request.UserId, cancellationToken);
        await publisher.Publish(SecurityAudit.Event(principal, LoginAuditActions.AccessCodeIssued, LoginAuditActions.UserResource, request.UserId.ToString(), principal.AccountId), cancellationToken);
        return code;
    }
}

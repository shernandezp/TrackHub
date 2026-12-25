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

using Common.Application.Exceptions;
using Common.Application.Interfaces;
using TrackHub.Security.Application.Audit.Events;
using TrackHub.Security.Domain.Constants;

namespace TrackHub.Security.Application.Logins.Commands;

[Authorize(Resource = Resources.Profile, Action = Actions.Edit, PrincipalTypes = "User")]
[RateLimiting(PermitLimit = 5, WindowSeconds = 60)]
public readonly record struct RedeemAccessCodeCommand(string Code) : IRequest<bool>;

public class RedeemAccessCodeCommandHandler(IMembershipReader reader, IMembershipWriter writer, IUser user, IPublisher publisher, ICurrentPrincipal principal)
    : IRequestHandler<RedeemAccessCodeCommand, bool>
{
    private Guid UserId { get; } = Guid.TryParse(user.Id, out var userId) ? userId : throw new UnauthorizedAccessException();

    public async Task<bool> Handle(RedeemAccessCodeCommand request, CancellationToken cancellationToken)
    {
        var waiting = await reader.GetPendingAccessCodesAsync(UserId, cancellationToken);
        var redeemed = AccessCodes.Redeemable(waiting, request.Code.Trim(), DateTimeOffset.UtcNow);
        if (redeemed is null)
        {
            await writer.RecordAccessCodeFailureAsync(UserId, cancellationToken);
            throw ConflictException.WithCode(LoginErrorCodes.AccessCodeInvalid);
        }

        await writer.RedeemAccessCodeAsync(UserId, redeemed.UserId, cancellationToken);
        await publisher.Publish(
            SecurityAudit.Event(principal, LoginAuditActions.AccessCodeRedeemed, LoginAuditActions.UserResource, redeemed.UserId.ToString(), redeemed.AccountId),
            cancellationToken);
        return true;
    }
}

public sealed class RedeemAccessCodeCommandValidator : AbstractValidator<RedeemAccessCodeCommand>
{
    public RedeemAccessCodeCommandValidator()
        => RuleFor(v => v.Code).NotEmpty().MaximumLength(ColumnMetadata.DefaultFieldLength);
}

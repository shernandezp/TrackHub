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

namespace TrackHub.Security.Application.Logins.Queries;

// The one read that crosses accounts: it is keyed by the caller's own login, never by a parameter.
[Authorize(Resource = Resources.Profile, Action = Actions.Read, PrincipalTypes = "User")]
public readonly record struct MyMembershipsQuery : IRequest<IReadOnlyCollection<MembershipVm>>;

public class MyMembershipsQueryHandler(IMembershipReader reader, IUser user)
    : IRequestHandler<MyMembershipsQuery, IReadOnlyCollection<MembershipVm>>
{
    private Guid UserId { get; } = Guid.TryParse(user.Id, out var userId) ? userId : throw new UnauthorizedAccessException();

    public async Task<IReadOnlyCollection<MembershipVm>> Handle(MyMembershipsQuery request, CancellationToken cancellationToken)
        => await reader.GetUsableOfSameLoginAsync(UserId, cancellationToken);
}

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

using Common.Application.Paging;
using Common.Application.Interfaces;

namespace TrackHub.Manager.Application.Staff.Queries;

// Held by dispatchers (Trips/Read), like the staff lookup: names and ids only.
[Authorize(Resource = Resources.Trips, Action = Actions.Read)]
[AccountScopeEnforcedInHandler]
public readonly record struct GetAssignableStaffQuery(Guid TransporterId) : IRequest<IReadOnlyCollection<StaffLookupVm>>;

public class GetAssignableStaffQueryHandler(IStaffMemberReader reader, IUserReader userReader, IUser user) : IRequestHandler<GetAssignableStaffQuery, IReadOnlyCollection<StaffLookupVm>>
{
    private Guid UserId { get; } = Guid.TryParse(user.Id, out var userId) ? userId : throw new UnauthorizedAccessException();

    public async Task<IReadOnlyCollection<StaffLookupVm>> Handle(GetAssignableStaffQuery request, CancellationToken cancellationToken)
    {
        var caller = await userReader.GetUserAsync(UserId, cancellationToken);
        var rows = await reader.GetAssignableStaffAsync(caller.AccountId, request.TransporterId, LookupLimits.FetchSize, cancellationToken);
        return LookupLimits.EnsureWithinCeiling(rows, "assignableStaff");
    }
}

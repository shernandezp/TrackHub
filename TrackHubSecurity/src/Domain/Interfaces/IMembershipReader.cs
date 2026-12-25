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

namespace TrackHub.Security.Domain.Interfaces;

public interface IMembershipReader
{
    Task<MembershipLookupVm> FindAsync(Guid accountId, string emailAddress, CancellationToken cancellationToken);

    /// <summary>The usable memberships of the login behind <paramref name="userId"/>, that one first.</summary>
    Task<IReadOnlyCollection<MembershipVm>> GetUsableOfSameLoginAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<string>> GetUsernamesStartingWithAsync(Guid accountId, string prefix, CancellationToken cancellationToken);

    /// <summary>The memberships of the login behind <paramref name="userId"/> that wait for their access code.</summary>
    Task<IReadOnlyCollection<PendingAccessCodeVm>> GetPendingAccessCodesAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Whether the login behind <paramref name="userId"/> also belongs to another account.</summary>
    Task<bool> IsLoginSharedAsync(Guid userId, CancellationToken cancellationToken);
}

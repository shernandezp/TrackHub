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

public interface IMembershipWriter
{
    Task<Guid> CreateWithLoginAsync(NewMembershipDto membership, string temporaryPassword, CancellationToken cancellationToken);

    /// <summary>For a login that opens nothing: its password is replaced, because an administrator of another account may know it.</summary>
    Task<Guid> CreateLinkedAsync(NewMembershipDto membership, Guid loginId, string temporaryPassword, CancellationToken cancellationToken);

    /// <inheritdoc cref="CreateLinkedAsync"/>
    Task LinkAsync(Guid userId, string temporaryPassword, CancellationToken cancellationToken);

    Task<Guid> CreatePendingAsync(NewMembershipDto membership, Guid loginId, AccessCodeDto accessCode, CancellationToken cancellationToken);

    /// <summary>False when the membership already held the role.</summary>
    Task<bool> EnsureRoleAsync(Guid userId, int roleId, CancellationToken cancellationToken);

    Task IssueAccessCodeAsync(Guid userId, AccessCodeDto accessCode, CancellationToken cancellationToken);

    /// <summary>The membership waits on the login behind <paramref name="callerUserId"/>.</summary>
    Task RedeemAccessCodeAsync(Guid callerUserId, Guid pendingUserId, CancellationToken cancellationToken);

    /// <summary>Counts a wrong code against every membership waiting on the login behind <paramref name="callerUserId"/>.</summary>
    Task RecordAccessCodeFailureAsync(Guid callerUserId, CancellationToken cancellationToken);
}

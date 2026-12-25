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

namespace TrackHub.AuthorityServer.Domain.Models;

public sealed record LoginCredentialVm(
    Guid LoginId,
    string Password,
    bool ResetRequired,
    int LoginAttempts,
    DateTimeOffset? LockedUntil,
    Guid SecurityStamp);

public sealed record LoginSessionVm(
    bool ResetRequired,
    DateTimeOffset? LockedUntil,
    Guid SecurityStamp);

public sealed record MembershipStateVm(
    Guid UserId,
    Guid AccountId,
    string? Role,
    int? RoleRank,
    Guid SecurityStamp,
    DateTimeOffset Created,
    bool Active,
    bool LinkPending);

public sealed record MembershipSessionVm(
    bool Active,
    bool LinkPending,
    Guid SecurityStamp,
    LoginSessionVm Login);

/// <summary><c>RoleRank</c> orders roles by privilege, the most privileged first; a membership without a role has none.</summary>
public sealed record MembershipVm(
    Guid UserId,
    Guid AccountId,
    string? Role,
    int? RoleRank,
    Guid SecurityStamp,
    DateTimeOffset Created);

public sealed record AuthenticatedLoginVm(
    Guid LoginId,
    Guid SecurityStamp,
    IReadOnlyList<MembershipVm> Memberships);

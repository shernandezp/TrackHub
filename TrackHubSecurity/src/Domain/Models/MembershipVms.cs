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

namespace TrackHub.Security.Domain.Models;

/// <summary>The only time either secret is readable: both are stored hashed.</summary>
public readonly record struct AddedUserVm(Guid UserId, string? TemporaryPassword, string? AccessCode);

public readonly record struct MembershipVm(Guid AccountId, Guid UserId, string? Role);

/// <summary><c>OpensNothing</c>: no membership of the login is usable, so its owner cannot sign in to redeem a code.</summary>
public readonly record struct MembershipLookupVm(Guid? LoginId, Guid? UserId, bool LinkPending, bool OpensNothing = false);

public sealed record PendingAccessCodeVm(Guid UserId, Guid AccountId, string CodeHash, DateTimeOffset? ExpiresAt);

public sealed record LoginPasswordVm(Guid LoginId, string PasswordHash, bool ResetRequired, int LoginAttempts, DateTimeOffset? LockedUntil);

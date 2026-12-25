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

namespace Common.Domain.Logins;

public static class LoginLockout
{
    public const int MaximumFailedAttempts = 5;
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(15);

    public static bool IsLocked(DateTimeOffset? lockedUntil, DateTimeOffset now) => lockedUntil > now;

    // An expired lock restarts the count; otherwise one wrong password after a lockout would lock
    // the login again for a whole window.
    public static (int Attempts, DateTimeOffset? LockedUntil) AfterFailure(int attempts, DateTimeOffset? lockedUntil, DateTimeOffset now)
    {
        var counted = (lockedUntil <= now ? 0 : attempts) + 1;
        return (counted, counted >= MaximumFailedAttempts ? now.Add(Duration) : null);
    }
}

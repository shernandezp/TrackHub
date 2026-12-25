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

using Common.Domain.Logins;
using FluentAssertions;

namespace Common.Domain.Tests.Logins;

public class LoginRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void AMembershipIsUsableOnlyWhenActiveAndNotPending(bool active, bool linkPending, bool usable)
        => LoginMembershipRule.IsUsable(active, linkPending).Should().Be(usable);

    [Fact]
    public void AFailureBelowTheLimitCountsWithoutLocking()
        => LoginLockout.AfterFailure(3, null, Now).Should().Be((4, (DateTimeOffset?)null));

    [Fact]
    public void TheFailureThatReachesTheLimitLocksForTheWindow()
        => LoginLockout.AfterFailure(LoginLockout.MaximumFailedAttempts - 1, null, Now)
            .Should().Be((LoginLockout.MaximumFailedAttempts, (DateTimeOffset?)Now.Add(LoginLockout.Duration)));

    [Fact]
    public void AnExpiredLockRestartsTheCount()
        => LoginLockout.AfterFailure(LoginLockout.MaximumFailedAttempts, Now.AddSeconds(-1), Now)
            .Should().Be((1, (DateTimeOffset?)null));

    [Fact]
    public void ALoginIsLockedOnlyWhileItsLockIsInTheFuture()
    {
        LoginLockout.IsLocked(Now.AddMinutes(1), Now).Should().BeTrue();
        LoginLockout.IsLocked(Now, Now).Should().BeFalse();
        LoginLockout.IsLocked(null, Now).Should().BeFalse();
    }
}

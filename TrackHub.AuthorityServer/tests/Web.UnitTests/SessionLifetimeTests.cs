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

using System.Security.Claims;
using TrackHub.AuthorityServer.Web.Helpers;

namespace Web.UnitTests;

[TestFixture]
public class SessionLifetimeTests
{
    private static readonly DateTimeOffset SignedInAt = new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static ClaimsPrincipal Empty() => new(new ClaimsIdentity("test"));

    private static ClaimsPrincipal SignedIn()
    {
        var principal = Empty();
        SessionLifetime.Begin(principal, SignedInAt);
        return principal;
    }

    [TestCase(29, false)]
    [TestCase(30, true)]
    public void ASession_EndsThirtyDaysAfterTheSignIn(int days, bool ended)
        => Assert.That(SessionLifetime.HasEnded(SignedIn(), SignedInAt.AddDays(days)), Is.EqualTo(ended));

    [Test]
    public void ARenewal_DoesNotRestartTheClock()
    {
        var session = SignedIn();

        Assert.That(SessionLifetime.Begin(session, SignedInAt.AddDays(20)), Is.False);
        Assert.That(SessionLifetime.HasEnded(session, SignedInAt.AddDays(31)), Is.True);
    }

    [Test]
    public void ATokenForAnotherAccount_KeepsTheOriginalSignIn()
    {
        var next = Empty();
        SessionLifetime.Continue(SignedIn(), next, SignedInAt.AddDays(20));

        Assert.That(SessionLifetime.HasEnded(next, SignedInAt.AddDays(31)), Is.True);
    }

    [Test]
    public void ASessionOlderThanTheClaim_IsNotEndedAtOnce()
        => Assert.That(SessionLifetime.HasEnded(Empty(), SignedInAt), Is.False);
}

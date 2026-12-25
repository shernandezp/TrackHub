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

using TrackHub.Security.Application.Logins;

namespace Application.UnitTests.Logins;

[TestFixture]
public class UsernamesTests
{
    [TestCase("ana.lopez@mail.com", "ana.lopez")]
    [TestCase(" Ana.Lopez@Mail.com ", "ana.lopez")]
    public void Usernames_ComeFromTheAddress(string emailAddress, string expected)
        => Assert.That(Usernames.FromEmailAddress(emailAddress), Is.EqualTo(expected));

    [Test]
    public void Usernames_TakeTheFirstFreeSuffix()
        => Assert.Multiple(() =>
        {
            Assert.That(Usernames.FirstFree("ana", []), Is.EqualTo("ana"));
            Assert.That(Usernames.FirstFree("ana", ["ANA", "ana2", "anabel"]), Is.EqualTo("ana3"));
        });
}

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

using Common.Domain.Constants;
using TrackHub.Security.Application.Logins;

namespace Application.UnitTests.Logins;

[TestFixture]
public class PasswordPolicyTests
{
    [TestCase("Passw0rd")]
    [TestCase("aB3aB3aB3aB3")]
    public void Failures_IsEmpty_ForACompliantPassword(string password)
        => Assert.That(PasswordPolicy.Failures(password), Is.Empty);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Sh0rt")]
    [TestCase("nouppercase1")]
    [TestCase("NOLOWERCASE1")]
    [TestCase("NoDigitsHere")]
    public void Failures_NamesWhatIsMissing(string? password)
        => Assert.That(PasswordPolicy.Failures(password), Is.Not.Empty);

    [Test]
    public void Failures_RefusesAPasswordLongerThanTheColumn()
        => Assert.That(PasswordPolicy.Failures("Aa1" + new string('x', ColumnMetadata.DefaultPasswordLength)), Has.Count.EqualTo(1));

    [Test]
    public void Generate_AlwaysSatisfiesThePolicy()
    {
        var generated = Enumerable.Range(0, 500).Select(_ => PasswordPolicy.Generate()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(generated, Has.All.Length.EqualTo(PasswordPolicy.GeneratedLength));
            Assert.That(generated.Where(p => PasswordPolicy.Failures(p).Count > 0), Is.Empty);
            Assert.That(generated, Is.Unique);
        });
    }
}

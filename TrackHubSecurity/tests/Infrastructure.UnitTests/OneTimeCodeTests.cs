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

using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Logins;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class OneTimeCodeTests
{
    [Test]
    public void Generate_IsAlwaysTheAskedNumberOfDigits()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => OneTimeCode.Generate(AccessCodePolicy.Digits)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(codes, Has.All.Length.EqualTo(AccessCodePolicy.Digits));
            Assert.That(codes.All(code => code.All(char.IsAsciiDigit)), Is.True);
        });
    }

    [Test]
    public void Hash_FitsTheColumn_AndMatchesOnlyItsOwnCode()
    {
        var hash = OneTimeCode.Hash("12345678");

        Assert.Multiple(() =>
        {
            Assert.That(hash, Has.Length.EqualTo(AccessCodePolicy.HashLength));
            Assert.That(OneTimeCode.Matches(hash, "12345678"), Is.True);
            Assert.That(OneTimeCode.Matches(hash, "12345679"), Is.False);
            Assert.That(OneTimeCode.Matches(null, "12345678"), Is.False);
        });
    }
}

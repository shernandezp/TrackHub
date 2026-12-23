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

using Common.Domain.Helpers;
using FluentAssertions;

namespace Common.Domain.Tests.Helpers;

public class CodeSequenceTests
{
    [Fact]
    public void TheFirstCodeOfAPeriodIsNumberOne()
        => CodeSequence.Format(CodeSequence.Head("VJ", "261222"), CodeSequence.NextNumber([], "VJ-261222-"), 3)
            .Should().Be("VJ-261222-001");

    [Fact]
    public void TheNextNumberFollowsTheHighestIssuedUnderTheSameHead()
        => CodeSequence.NextNumber(["VJ-261222-001", "VJ-261222-007", "VJ-261221-050", "OS-261222-099"], "VJ-261222-")
            .Should().Be(8);

    [Fact]
    public void CodesTypedByHandDoNotMoveTheSequence()
        => CodeSequence.NextNumber(["VJ-261222-VN10-38", "VJ-261222-", "VJ-261222-12a"], "VJ-261222-")
            .Should().Be(1);

    [Fact]
    public void ANumberWiderThanThePaddingIsNotTruncated()
        => CodeSequence.Format("BD-2026-", 12345).Should().Be("BD-2026-12345");
}

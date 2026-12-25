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

using Common.Application.Interfaces;
using TrackHub.Security.Application.Logins.Queries;

namespace Application.UnitTests.Logins;

[TestFixture]
public class MyMembershipsQueryHandlerTests
{
    [Test]
    public async Task MyMemberships_AreReadForTheCallerAndNobodyElse()
    {
        var callerId = Guid.NewGuid();
        var user = Mock.Of<IUser>(u => u.Id == callerId.ToString());
        var reader = new Mock<IMembershipReader>();
        MembershipVm[] mine = [new(Guid.NewGuid(), callerId, "User")];
        reader.Setup(r => r.GetUsableOfSameLoginAsync(callerId, It.IsAny<CancellationToken>())).ReturnsAsync(mine);

        var memberships = await new MyMembershipsQueryHandler(reader.Object, user).Handle(new MyMembershipsQuery(), CancellationToken.None);

        Assert.That(memberships, Is.EqualTo(mine));
        reader.Verify(r => r.GetUsableOfSameLoginAsync(It.Is<Guid>(id => id != callerId), It.IsAny<CancellationToken>()), Times.Never);
    }
}

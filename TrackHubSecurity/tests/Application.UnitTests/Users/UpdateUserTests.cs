// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using Common.Application.Exceptions;
using TrackHub.Security.Application.Users.Commands.Update;
using TrackHub.Security.Application.Users.Events;
using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Models;
using TrackHub.Security.Domain.Records;

namespace Application.UnitTests.Users;

[TestFixture]
internal class UpdateUserTests
{
    private const string StoredAddress = "ana@mail.com";

    private Mock<IUserWriter> _writerMock;
    private Mock<IUserReader> _readerMock;
    private Mock<IMembershipReader> _membershipsMock;
    private Mock<IPublisher> _publisherMock;
    private Mock<Common.Application.Interfaces.ICurrentPrincipal> _principalMock;

    [SetUp]
    public void Setup()
    {
        _writerMock = new Mock<IUserWriter>();
        _readerMock = new Mock<IUserReader>();
        _readerMock.Setup(r => r.GetUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new UserVm { EmailAddress = StoredAddress });
        _membershipsMock = new Mock<IMembershipReader>();
        _publisherMock = new Mock<IPublisher>();
        _principalMock = new Mock<Common.Application.Interfaces.ICurrentPrincipal>();
    }

    [Test]
    public async Task Handle_ValidCommand_UpdatesUserAndPublishesNotification()
    {
        var userDto = new UpdateUserDto { UserId = Guid.NewGuid(), EmailAddress = "new@mail.com" };
        var userId = userDto.UserId;
        var cancellationToken = new CancellationToken();

        _writerMock.Setup(m => m.UpdateUserAsync(userDto, cancellationToken))
                  .Returns(Task.CompletedTask);

        await Handler().Handle(new UpdateUserCommand { User = userDto }, cancellationToken);

        _writerMock.Verify(m => m.UpdateUserAsync(userDto, cancellationToken), Times.Once);

        _publisherMock.Verify(m => m.Publish(It.IsAny<UserUpdated.Notification>(), cancellationToken), Times.Once);
    }

    private UpdateUserCommandHandler Handler()
        => new(_writerMock.Object, _readerMock.Object, _membershipsMock.Object, _publisherMock.Object, _principalMock.Object);

    private void TheLoginIsShared(Guid userId)
        => _membershipsMock.Setup(m => m.IsLoginSharedAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

    [Test]
    public async Task Handle_RefusesToChangeAnAddressAnotherAccountShares()
    {
        var userDto = new UpdateUserDto { UserId = Guid.NewGuid(), EmailAddress = "other@mail.com" };
        TheLoginIsShared(userDto.UserId);

        var refusal = await Assert.ThrowsAsync<ConflictException>(() => Handler().Handle(new UpdateUserCommand { User = userDto }, CancellationToken.None));

        Assert.That(refusal!.Code, Is.EqualTo(LoginErrorCodes.LoginShared));
        _writerMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Handle_ASharedLoginKeepsItsAddress_AndTheRestIsUpdated()
    {
        var userDto = new UpdateUserDto { UserId = Guid.NewGuid(), EmailAddress = " Ana@Mail.com " };
        TheLoginIsShared(userDto.UserId);

        await Handler().Handle(new UpdateUserCommand { User = userDto }, CancellationToken.None);

        _writerMock.Verify(m => m.UpdateUserAsync(userDto, It.IsAny<CancellationToken>()), Times.Once);
    }
}

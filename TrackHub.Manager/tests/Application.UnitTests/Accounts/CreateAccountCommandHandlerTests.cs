// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using TrackHub.Manager.Application.Accounts.Commands.Create;
using TrackHub.Manager.Application.Accounts.Events;
using TrackHub.Manager.Domain.Records;
using TrackHub.Manager.Domain.Interfaces;

namespace Application.UnitTests.Accounts;

[TestFixture]
public class CreateAccountCommandHandlerTests
{
    private Mock<IAccountWriter> _accountWriterMock;
    private static readonly Guid UnfinishedId = Guid.NewGuid();
    private Mock<ISecurityWriter> _securityWriterMock;
    private Mock<IPublisher> _publisherMock;
    private CreateAccountCommandHandler _handler;

    [SetUp]
    public void Setup()
    {
        _accountWriterMock = new Mock<IAccountWriter>();
        _securityWriterMock = new Mock<ISecurityWriter>();
        _publisherMock = new Mock<IPublisher>();

        _handler = new CreateAccountCommandHandler(
            _accountWriterMock.Object,
            Mock.Of<IAccountReader>(r => r.GetAccountAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()) == Task.FromResult(new AccountVm { AccountId = UnfinishedId })),
            _securityWriterMock.Object,
            new GpsIntegration.PassThroughAtomicWrite(),
            _publisherMock.Object);
    }

    [Test]
    public async Task Handle_WhenCalled_CreatesAccountPublishesAndCreatesUser()
    {
        var accountDto = new AccountDto(
            "Acme",
            "Description",
            (short)1,
            true,
            "P@ssw0rd",
            "admin@acme.local",
            "John",
            "Doe");

        var accountVm = new AccountVm(
            Guid.NewGuid(),
            accountDto.Name,
            accountDto.Description,
            default,
            accountDto.TypeId,
            Common.Domain.Enums.AccountStatus.Active,
            2,
            accountDto.Active,
            "UTC",
            DateTimeOffset.UtcNow, 0);

        _accountWriterMock.Setup(w => w.CreateAccountAsync(It.IsAny<AccountDto>(), CancellationToken.None))
            .ReturnsAsync(accountVm);

        _securityWriterMock.Setup(s => s.CreateUserAsync(It.IsAny<CreateUserDto>(), CancellationToken.None))
            .ReturnsAsync(new UserVm(Guid.NewGuid(), "user", true, accountVm.AccountId));

        var command = new CreateAccountCommand(accountDto);

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result, Is.EqualTo(accountVm));
        _publisherMock.Verify(p => p.Publish(It.IsAny<AccountCreated.Notification>(), CancellationToken.None), Times.Once);
        _securityWriterMock.Verify(s => s.CreateUserAsync(It.Is<CreateUserDto>(d => d.AccountId == accountVm.AccountId && d.EmailAddress == accountDto.EmailAddress && d.Password == accountDto.Password), CancellationToken.None), Times.Once);
    }

    [Test]
    public async Task Handle_AfterAnAttemptWhoseUserWasRefused_FinishesThatAccountInsteadOfAddingAnother()
    {
        _accountWriterMock.Setup(w => w.FindWithoutUsersAsync("Acme", It.IsAny<CancellationToken>())).ReturnsAsync(UnfinishedId);

        var result = await _handler.Handle(
            new CreateAccountCommand(new AccountDto("Acme", null, 1, true, "P@ssw0rd", "other@acme.local", "John", "Doe")), CancellationToken.None);

        Assert.That(result.AccountId, Is.EqualTo(UnfinishedId));
        _accountWriterMock.Verify(w => w.CreateAccountAsync(It.IsAny<AccountDto>(), It.IsAny<CancellationToken>()), Times.Never);
        _securityWriterMock.Verify(s => s.CreateUserAsync(It.Is<CreateUserDto>(d => d.AccountId == UnfinishedId), It.IsAny<CancellationToken>()), Times.Once);
    }
}

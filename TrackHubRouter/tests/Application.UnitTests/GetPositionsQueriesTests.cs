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

using Application.UnitTests;
using Moq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TrackHub.Router.Application.DevicePositions.Commands.Sync;
using TrackHub.Router.Application.DevicePositions.Queries.Get;
using TrackHub.Router.Domain.Interfaces;
using TrackHub.Router.Domain.Interfaces.Registry;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Domain.Models;
using Common.Domain.Enums;
using Common.Mediator;
using Common.Application.Exceptions;
using Common.Application.Interfaces;
using Common.Domain.Constants;
using TrackHub.Router.Domain.Records;
using TrackHub.Router.Domain.Interfaces.Operator;
using TrackHub.Router.Application.DevicePositions.Events;

namespace TrackHub.Router.Application.UnitTests.DevicePositions.Queries.Get;

[TestFixture]
public class GetPositionsQueriesTests : TestsContext
{
    private Mock<IConfiguration> _configurationMock = null!;
    private Mock<IPositionRegistry> _positionRegistryMock = null!;
    private Mock<IDeviceTransporterReader> _deviceReaderMock = null!;
    private Mock<IOperatorReader> _operatorReaderMock = null!;
    private Mock<IOperatorSystemReader> _operatorSystemReaderMock = null!;
    private Mock<ITransporterPositionReader> _transporterPositionReaderMock = null!;
    private Mock<IPositionSystemWriter> _positionSystemWriterMock = null!;
    private Mock<IGroupVisibilityReader> _groupVisibilityReaderMock = null!;
    private Mock<ICurrentPrincipal> _principalMock = null!;

    [SetUp]
    public void SetUp()
    {
        _configurationMock = new Mock<IConfiguration>();
        _positionRegistryMock = new Mock<IPositionRegistry>();
        _deviceReaderMock = new Mock<IDeviceTransporterReader>();
        _operatorReaderMock = new Mock<IOperatorReader>();
        // The system reader is the same operator set, read with the Router service identity, so it
        // mirrors whatever the caller-scoped reader is configured to return.
        _operatorSystemReaderMock = new Mock<IOperatorSystemReader>();
        _operatorSystemReaderMock.Setup(x => x.GetOperatorAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, CancellationToken ct) => _operatorReaderMock.Object.GetOperatorAsync(id, ct));
        _operatorSystemReaderMock.Setup(x => x.GetOperatorsByAccountsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken ct) => _operatorReaderMock.Object.GetOperatorsAsync(ct));
        _transporterPositionReaderMock = new Mock<ITransporterPositionReader>();
        _positionSystemWriterMock = new Mock<IPositionSystemWriter>();
        _groupVisibilityReaderMock = new Mock<IGroupVisibilityReader>();
        _principalMock = new Mock<ICurrentPrincipal>();
        _principalMock.SetupGet(x => x.AccountId).Returns(Guid.NewGuid());

        _configurationMock.Setup(x => x["AppSettings:EncryptionKey"]).Returns("4F2C2E66-107F-452A-ACDE-402DFD47B84C");
    }

    private static IProviderCapabilityCatalog AllCapabilities()
    {
        var catalog = new Mock<IProviderCapabilityCatalog>();
        catalog
            .Setup(c => c.Supports(It.IsAny<ProtocolType>(), It.IsAny<TrackHub.Router.Domain.Enumerators.ProviderCapability>()))
            .Returns(true);
        return catalog.Object;
    }

    private static IDeviceCatalogCache PassThroughCache()
    {
        var cache = new Mock<IDeviceCatalogCache>();
        cache
            .Setup(c => c.GetOrLoadAsync(
                It.IsAny<Guid>(),
                It.IsAny<Guid>(),
                It.IsAny<DateTimeOffset?>(),
                It.IsAny<Func<CancellationToken, Task<IEnumerable<DeviceTransporterVm>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns<Guid, Guid, DateTimeOffset?, Func<CancellationToken, Task<IEnumerable<DeviceTransporterVm>>>, CancellationToken>(
                (_, _, _, loader, ct) => loader(ct));
        return cache.Object;
    }

    [Test]
    public async Task GetPositionsByOperator_WithCredential_PublishesPositions()
    {
        // Arrange
        var publisherMock = new Mock<IPublisher>();
        var readerMock = new Mock<IPositionReader>();

        var operatorId = Guid.NewGuid();
        var operatorVm = new OperatorVm(operatorId, (int)ProtocolType.CommandTrack, Guid.NewGuid(), TestCredentialTokenVm);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);

        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 }]);

        _positionRegistryMock.Setup(x => x.GetReader(It.IsAny<ProtocolType>())).Returns(readerMock.Object);
        _deviceReaderMock.Setup(x => x.GetDeviceTransporterAsync(account.AccountId, operatorId, It.IsAny<CancellationToken>())).ReturnsAsync([new DeviceTransporterVm { TransporterId = Guid.NewGuid() }]);

        var handler = new GetPositionsByOperatorCommandHandler(
            publisherMock.Object,
            _configurationMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            PassThroughCache(),
            AllCapabilities(),
            Mock.Of<ILogger<GetPositionsByOperatorCommandHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionsByOperatorCommand(operatorVm, account), CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        publisherMock.Verify(x => x.Publish(It.IsAny<PositionsRetrieved.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionsByOperator_ProviderThrows_PublishesNotificationWithProviderError()
    {
        // A provider fetch that throws must be surfaced on the
        // notification (ProviderErrorCode) rather than swallowed to an empty success.
        var publisherMock = new Mock<IPublisher>();
        var readerMock = new Mock<IPositionReader>();

        var operatorId = Guid.NewGuid();
        var operatorVm = new OperatorVm(operatorId, (int)ProtocolType.CommandTrack, Guid.NewGuid(), TestCredentialTokenVm);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);

        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("provider down"));

        _positionRegistryMock.Setup(x => x.GetReader(It.IsAny<ProtocolType>())).Returns(readerMock.Object);
        _deviceReaderMock.Setup(x => x.GetDeviceTransporterAsync(account.AccountId, operatorId, It.IsAny<CancellationToken>())).ReturnsAsync([new DeviceTransporterVm { TransporterId = Guid.NewGuid() }]);

        var handler = new GetPositionsByOperatorCommandHandler(
            publisherMock.Object,
            _configurationMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            PassThroughCache(),
            AllCapabilities(),
            Mock.Of<ILogger<GetPositionsByOperatorCommandHandler>>());

        // Act — must not throw; the error is carried on the notification.
        var result = await handler.Handle(new GetPositionsByOperatorCommand(operatorVm, account), CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        publisherMock.Verify(x => x.Publish(
            It.Is<PositionsRetrieved.Notification>(n => n.ProviderErrorCode == "InvalidOperationException"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionsByOperator_LoginRefused_PublishesAFailedRun()
    {
        var reader = new Mock<IPositionReader>();
        reader.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).ThrowsAsync(new UnauthorizedAccessException("bad password"));
        _positionRegistryMock.Setup(x => x.GetReader(It.IsAny<ProtocolType>())).Returns(reader.Object);
        var publisher = new Mock<IPublisher>();
        var handler = new GetPositionsByOperatorCommandHandler(
            publisher.Object, _configurationMock.Object, _positionRegistryMock.Object, _deviceReaderMock.Object,
            PassThroughCache(), AllCapabilities(), Mock.Of<ILogger<GetPositionsByOperatorCommandHandler>>());

        await handler.Handle(new GetPositionsByOperatorCommand(
            new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, Guid.NewGuid(), TestCredentialTokenVm),
            new AccountSettingsVm(Guid.NewGuid(), 10, false, false)), CancellationToken.None);

        publisher.Verify(x => x.Publish(
            It.Is<PositionsRetrieved.Notification>(n => n.ProviderErrorCode == nameof(UnauthorizedAccessException)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionsByUser_GroupFilter_ReturnsOnlyTheGroupsTransporters()
    {
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var inGroup = new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 };
        var outside = new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([inGroup, outside]);

        _positionRegistryMock.Setup(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>())).Returns([readerMock.Object]);
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        _deviceReaderMock.Setup(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DeviceTransporterVm { TransporterId = inGroup.TransporterId }, new DeviceTransporterVm { TransporterId = outside.TransporterId }]);
        _deviceReaderMock.Setup(x => x.GetTransporterIdsByGroupAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync([inGroup.TransporterId]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        var result = await handler.Handle(new GetPositionsByUserQuery(GroupId: 7), CancellationToken.None);

        Assert.That(result.Select(p => p.TransporterId), Is.EquivalentTo(new[] { inGroup.TransporterId }));
    }

    [Test]
    public async Task GetPositionsByUser_KeepsOnlyTheNewestFixPerTransporter()
    {
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var truck = Guid.NewGuid();
        var van = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var truckNewest = new PositionVm { TransporterId = truck, DeviceDateTime = now, Latitude = 4.70 };
        var truckOlder = new PositionVm { TransporterId = truck, DeviceDateTime = now.AddMinutes(-5), Latitude = 4.60 };
        var vanOnly = new PositionVm { TransporterId = van, DeviceDateTime = now.AddMinutes(-30), Latitude = 6.25 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([truckNewest, vanOnly, truckOlder]);

        _positionRegistryMock.Setup(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>())).Returns([readerMock.Object]);
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        _deviceReaderMock.Setup(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DeviceTransporterVm { TransporterId = truck }, new DeviceTransporterVm { TransporterId = van }]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        var result = await handler.Handle(new GetPositionsByUserQuery(), CancellationToken.None);

        Assert.That(result.Select(p => (p.TransporterId, p.Latitude)), Is.EquivalentTo(new[] { (truck, 4.70), (van, 6.25) }));
    }

    [Test]
    public async Task GetPositionsByUser_UnknownOperatorFilter_ReturnsNothing()
    {
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, Guid.NewGuid(), TestCredentialTokenVm)]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(Guid.NewGuid()).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        var result = await handler.Handle(new GetPositionsByUserQuery(OperatorId: Guid.NewGuid()), CancellationToken.None);

        Assert.That(result, Is.Empty);
    }

    [Test]
    public async Task GetPositionsByOperator_WithNullCredential_DoesNotPublish()
    {
        // Arrange
        var publisherMock = new Mock<IPublisher>();

        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, Guid.NewGuid(), null);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);

        var handler = new GetPositionsByOperatorCommandHandler(
            publisherMock.Object,
            _configurationMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            PassThroughCache(),
            AllCapabilities(),
            Mock.Of<ILogger<GetPositionsByOperatorCommandHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionsByOperatorCommand(operatorVm, account), CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        publisherMock.Verify(x => x.Publish(It.IsAny<PositionsRetrieved.Notification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task GetPositionByTransporter_ReturnsPosition_WhenCredentialPresent()
    {
        // Arrange
        var readerMock = new Mock<IPositionReader>();
        var operatorId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, Guid.NewGuid(), TestCredentialTokenVm);
        var device = new DeviceTransporterVm { TransporterId = operatorId };

        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.GetDevicePositionAsync(device, It.IsAny<CancellationToken>())).ReturnsAsync(new PositionVm { TransporterId = device.TransporterId, DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 });

        _positionRegistryMock.Setup(x => x.GetReader(It.IsAny<ProtocolType>())).Returns(readerMock.Object);
        _operatorReaderMock.Setup(x => x.GetOperatorByTransporterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(operatorVm);
        _operatorReaderMock.Setup(x => x.GetOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>())).ReturnsAsync(operatorVm);
        _deviceReaderMock.Setup(x => x.GetDevicesTransporterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(device);

        var modeResolver = ModeResolverForDisabled(operatorVm.AccountId);
        var handler = new GetPositionByTransporterQueryHandler(
            _configurationMock.Object,
            modeResolver.Object,
            _operatorReaderMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            _groupVisibilityReaderMock.Object,
            _principalMock.Object,
            Mock.Of<ILogger<GetPositionByTransporterQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionByTransporterQuery(device.TransporterId), CancellationToken.None);

        // Assert
        Assert.That(result.TransporterId, Is.EqualTo(device.TransporterId));
        modeResolver.Verify(x => x.IsIntegrationEnabledAsync(operatorVm.AccountId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionByTransporter_WhenGpsIntegrationEnabled_ReturnsCachedPosition()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var transporterId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var cachedPosition = new PositionVm { TransporterId = transporterId, DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 };

        _operatorReaderMock.Setup(x => x.GetOperatorByTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionAsync(operatorVm.OperatorId, transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cachedPosition);

        var handler = new GetPositionByTransporterQueryHandler(
            _configurationMock.Object,
            ModeResolverForEnabled(accountId).Object,
            _operatorReaderMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            _groupVisibilityReaderMock.Object,
            _principalMock.Object,
            Mock.Of<ILogger<GetPositionByTransporterQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionByTransporterQuery(transporterId), CancellationToken.None);

        // Assert
        Assert.That(result.TransporterId, Is.EqualTo(transporterId));
        _positionRegistryMock.Verify(x => x.GetReader(It.IsAny<ProtocolType>()), Times.Never);
        _deviceReaderMock.Verify(x => x.GetDevicesTransporterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task GetPositionByTransporter_WhenLiveProviderFails_ReturnsCachedPosition()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var transporterId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var device = new DeviceTransporterVm { TransporterId = transporterId };
        var cachedPosition = new PositionVm { TransporterId = transporterId, DeviceDateTime = DateTimeOffset.UtcNow.AddMinutes(-5), Latitude = 4.65, Longitude = -74.05 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(device, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("provider unavailable"));

        _positionRegistryMock.Setup(x => x.GetReader(ProtocolType.CommandTrack)).Returns(readerMock.Object);
        _operatorReaderMock.Setup(x => x.GetOperatorByTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _operatorReaderMock.Setup(x => x.GetOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _deviceReaderMock.Setup(x => x.GetDevicesTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionAsync(operatorVm.OperatorId, transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cachedPosition);

        var handler = new GetPositionByTransporterQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _operatorReaderMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            _groupVisibilityReaderMock.Object,
            _principalMock.Object,
            Mock.Of<ILogger<GetPositionByTransporterQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionByTransporterQuery(transporterId), CancellationToken.None);

        // Assert
        Assert.That(result.TransporterId, Is.EqualTo(transporterId));
        readerMock.Verify(x => x.GetDevicePositionAsync(device, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionByTransporter_WhenLiveProviderReturnsDefault_ReturnsCachedPosition()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var transporterId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var device = new DeviceTransporterVm { TransporterId = transporterId };
        var cachedPosition = new PositionVm { TransporterId = transporterId, DeviceDateTime = DateTimeOffset.UtcNow.AddMinutes(-5), Latitude = 4.65, Longitude = -74.05 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(device, It.IsAny<CancellationToken>()))
            .ReturnsAsync(default(PositionVm));

        _positionRegistryMock.Setup(x => x.GetReader(ProtocolType.CommandTrack)).Returns(readerMock.Object);
        _operatorReaderMock.Setup(x => x.GetOperatorByTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _operatorReaderMock.Setup(x => x.GetOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _deviceReaderMock.Setup(x => x.GetDevicesTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionAsync(operatorVm.OperatorId, transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cachedPosition);

        var handler = new GetPositionByTransporterQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _operatorReaderMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            _groupVisibilityReaderMock.Object,
            _principalMock.Object,
            Mock.Of<ILogger<GetPositionByTransporterQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionByTransporterQuery(transporterId), CancellationToken.None);

        // Assert
        Assert.That(result.TransporterId, Is.EqualTo(transporterId));
    }

    [Test]
    public async Task GetPositionByTransporter_OnDemand_RefusesAUserOutsideTheTransporterGroups()
    {
        var accountId = Guid.NewGuid();
        var transporterId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);

        _operatorReaderMock.Setup(x => x.GetOperatorByTransporterAsync(transporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operatorVm);
        _principalMock.SetupGet(x => x.PrincipalType).Returns(PrincipalType.User);
        _principalMock.SetupGet(x => x.UserId).Returns(userId);
        _principalMock.SetupGet(x => x.Role).Returns(Roles.User);
        _groupVisibilityReaderMock
            .Setup(x => x.ValidateGroupVisibilityAsync(accountId, userId, "Transporter", transporterId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var handler = new GetPositionByTransporterQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _operatorReaderMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            _groupVisibilityReaderMock.Object,
            _principalMock.Object,
            Mock.Of<ILogger<GetPositionByTransporterQueryHandler>>());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(new GetPositionByTransporterQuery(transporterId), CancellationToken.None));
        _positionRegistryMock.Verify(x => x.GetReader(It.IsAny<ProtocolType>()), Times.Never);
    }

    [Test]
    public async Task GetPositionsByUser_WhenGpsIntegrationDisabled_ReadsProviderOnDemand()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var device = new DeviceTransporterVm { TransporterId = Guid.NewGuid() };
        var livePosition = new PositionVm { TransporterId = device.TransporterId, DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([livePosition]);

        _positionRegistryMock.Setup(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>())).Returns([readerMock.Object]);
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        _deviceReaderMock.Setup(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>())).ReturnsAsync([device]);

        var modeResolver = ModeResolverForDisabled(accountId);
        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            modeResolver.Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionsByUserQuery(), CancellationToken.None);

        // Assert
        Assert.That(result.Single().TransporterId, Is.EqualTo(livePosition.TransporterId));
        _positionRegistryMock.Verify(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>()), Times.Once);
        _deviceReaderMock.Verify(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()), Times.Once);
        _transporterPositionReaderMock.Verify(x => x.GetTransporterPositionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        modeResolver.Verify(x => x.IsIntegrationEnabledAsync(accountId, It.IsAny<CancellationToken>()), Times.Once);
        // On-demand mode: the Router API persists the provider read with its service identity.
        _positionSystemWriterMock.Verify(x => x.AddOrUpdatePositionAsync(
            It.Is<IEnumerable<PositionVm>>(p => p.Single().TransporterId == livePosition.TransporterId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetPositionsByUser_WhenGpsIntegrationEnabled_ReturnsCachedPositions()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var cachedPosition = new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 };

        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        // Stored-projection operators are read through ONE batched Telemetry call.
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionsAsync(
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == operatorVm.OperatorId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([cachedPosition]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForEnabled(accountId).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionsByUserQuery(), CancellationToken.None);

        // Assert
        Assert.That(result.Single().TransporterId, Is.EqualTo(cachedPosition.TransporterId));
        _positionRegistryMock.Verify(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>()), Times.Never);
        _deviceReaderMock.Verify(x => x.GetVisibleDeviceTransportersByOperatorAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _transporterPositionReaderMock.Verify(x => x.GetTransporterPositionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        // Background-sync mode: the query only reads the cached projection; it never writes.
        _positionSystemWriterMock.Verify(x => x.AddOrUpdatePositionAsync(
            It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task GetPositionsByUser_UnitsWithoutAUsableLiveFix_KeepTheirStoredPosition()
    {
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var (live, omitted, noFix) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        PositionVm At(Guid transporterId, double latitude) => new() { TransporterId = transporterId, DeviceDateTime = DateTimeOffset.UtcNow, Latitude = latitude };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([At(live, 4), At(noFix, 0)]);

        _positionRegistryMock.Setup(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>())).Returns([readerMock.Object]);
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        _deviceReaderMock.Setup(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([.. new[] { live, omitted, noFix }.Select(id => new DeviceTransporterVm { TransporterId = id })]);
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([At(live, 7), At(omitted, 5), At(noFix, 6)]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        var result = await handler.Handle(new GetPositionsByUserQuery(), CancellationToken.None);

        Assert.That(result.Select(p => (p.TransporterId, p.Latitude)), Is.EquivalentTo(new[] { (live, 4d), (omitted, 5d), (noFix, 6d) }));
    }

    [Test]
    public async Task GetPositionsByUser_WhenLiveProviderReturnsNoPositions_ReturnsCachedPositions()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var operatorVm = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId, TestCredentialTokenVm);
        var device = new DeviceTransporterVm { TransporterId = Guid.NewGuid() };
        var cachedPosition = new PositionVm { TransporterId = device.TransporterId, DeviceDateTime = DateTimeOffset.UtcNow.AddMinutes(-10), Latitude = 4.65, Longitude = -74.05 };

        var readerMock = new Mock<IPositionReader>();
        readerMock.SetupGet(x => x.Protocol).Returns(ProtocolType.CommandTrack);
        readerMock.Setup(x => x.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readerMock.Setup(x => x.GetDevicePositionAsync(It.IsAny<IEnumerable<DeviceTransporterVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _positionRegistryMock.Setup(x => x.GetReaders(It.IsAny<IEnumerable<ProtocolType>>())).Returns([readerMock.Object]);
        _operatorReaderMock.Setup(x => x.GetOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([operatorVm]);
        _deviceReaderMock.Setup(x => x.GetVisibleDeviceTransportersByOperatorAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>())).ReturnsAsync([device]);
        _transporterPositionReaderMock
            .Setup(x => x.GetTransporterPositionAsync(operatorVm.OperatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([cachedPosition]);

        var handler = new GetPositionsByUserQueryHandler(
            _configurationMock.Object,
            ModeResolverForDisabled(accountId).Object,
            _principalMock.Object,
            _operatorSystemReaderMock.Object,
            _positionRegistryMock.Object,
            _deviceReaderMock.Object,
            _transporterPositionReaderMock.Object,
            _positionSystemWriterMock.Object,
            Mock.Of<ILogger<GetPositionsByUserQueryHandler>>());

        // Act
        var result = await handler.Handle(new GetPositionsByUserQuery(), CancellationToken.None);

        // Assert
        Assert.That(result.Single().TransporterId, Is.EqualTo(cachedPosition.TransporterId));
    }
}

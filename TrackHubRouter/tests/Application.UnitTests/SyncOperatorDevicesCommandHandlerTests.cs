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

using TrackHub.Router.Domain.Enumerators;
using Common.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using TrackHub.Router.Application.DevicePositions.Commands.Sync;
using TrackHub.Router.Domain.Interfaces;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Domain.Interfaces.Operator;
using TrackHub.Router.Domain.Interfaces.Registry;
using TrackHub.Router.Domain.Models;
using TrackHub.Router.Domain.Records;

namespace Application.UnitTests;

[TestFixture]
public class SyncOperatorDevicesCommandHandlerTests : TestsContext
{
    private Mock<IConfiguration> _configurationMock = null!;
    private Mock<IDeviceRegistry> _deviceRegistryMock = null!;
    private Mock<IDeviceSyncWriter> _deviceSyncWriterMock = null!;
    private Mock<IOperatorSyncRunWriter> _syncRunWriterMock = null!;
    private Mock<IOperatorHealthCheckSystemWriter> _healthWriterMock = null!;
    private Mock<IAlertEventWriter> _alertWriterMock = null!;
    private Mock<IExternalDeviceReader> _readerMock = null!;
    private Mock<IOperatorSyncLock> _syncLockMock = null!;

    [SetUp]
    public void SetUp()
    {
        _configurationMock = new Mock<IConfiguration>();
        _configurationMock.Setup(x => x["AppSettings:EncryptionKey"]).Returns("4F2C2E66-107F-452A-ACDE-402DFD47B84C");

        _syncLockMock = new Mock<IOperatorSyncLock>();
        _syncLockMock.Setup(x => x.AcquireAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<IDisposable>());

        _deviceRegistryMock = new Mock<IDeviceRegistry>();
        _deviceSyncWriterMock = new Mock<IDeviceSyncWriter>();
        _syncRunWriterMock = new Mock<IOperatorSyncRunWriter>();
        _healthWriterMock = new Mock<IOperatorHealthCheckSystemWriter>();
        _alertWriterMock = new Mock<IAlertEventWriter>();
        _readerMock = new Mock<IExternalDeviceReader>();
        _readerMock.SetupGet(r => r.Protocol).Returns(ProtocolType.CommandTrack);
        _readerMock.Setup(r => r.Init(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _deviceRegistryMock.Setup(r => r.GetReader(It.IsAny<ProtocolType>())).Returns(_readerMock.Object);
    }

    private SyncOperatorDevicesCommandHandler CreateHandler(ISyncTelemetryRecorder? recorder = null) => new(
        _configurationMock.Object,
        _deviceRegistryMock.Object,
        _deviceSyncWriterMock.Object,
        recorder ?? new TrackHub.Router.Application.Sync.DirectSyncTelemetryRecorder(_syncRunWriterMock.Object, _healthWriterMock.Object, _alertWriterMock.Object),
        _alertWriterMock.Object,
        _syncLockMock.Object,
        AllCapabilities(),
        Mock.Of<ILogger<SyncOperatorDevicesCommandHandler>>());

    private static IProviderCapabilityCatalog AllCapabilities()
    {
        var catalog = new Mock<IProviderCapabilityCatalog>();
        catalog
            .Setup(c => c.Supports(It.IsAny<ProtocolType>(), It.IsAny<TrackHub.Router.Domain.Enumerators.ProviderCapability>()))
            .Returns(true);
        return catalog.Object;
    }

    private static OperatorVm OperatorWith(CredentialTokenVm? credential, Guid? accountId = null) =>
        new(Guid.NewGuid(), (int)ProtocolType.CommandTrack, accountId ?? Guid.NewGuid(), credential);

    private static AccountSettingsVm EnabledAccount(Guid accountId) =>
        new(accountId, 0, false, false, GpsIntegrationEnabled: true);

    [Test]
    public async Task Handle_NoCredential_IsSkippedAndRecordsNothing()
    {
        var op = OperatorWith(null);
        var account = EnabledAccount(op.AccountId);

        var result = await CreateHandler().Handle(
            new SyncOperatorDevicesCommand(op, "MANUAL"), CancellationToken.None);

        Assert.That(result, Is.EqualTo(OperatorRunOutcome.Skipped));
        _syncRunWriterMock.Verify(w => w.RecordAsync(It.IsAny<OperatorSyncRunDto>(), It.IsAny<CancellationToken>()), Times.Never);
        _healthWriterMock.Verify(w => w.RecordAsync(It.IsAny<OperatorHealthCheckDto>(), It.IsAny<CancellationToken>()), Times.Never);
        _alertWriterMock.Verify(w => w.RecordAsync(It.IsAny<AlertEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Handle_Success_RecordsSucceededRunAndPushesDevices()
    {
        var op = OperatorWith(TestCredentialTokenVm);
        var account = EnabledAccount(op.AccountId);
        var devices = new[]
        {
            new DeviceVm(Guid.NewGuid(), 1, "S1", "Device 1", 0, 0, "Dev1", "hash", "ACTIVE"),
            new DeviceVm(Guid.NewGuid(), 2, "S2", "Device 2", 0, 0, "Dev2", "hash2", "ACTIVE")
        };
        _readerMock.Setup(r => r.GetDevicesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(devices);
        // Manager returns the counts; the Router records the run.
        _deviceSyncWriterMock.Setup(w => w.SynchronizeAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IEnumerable<SynchronizedDeviceDto>>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceSyncCountsVm(DevicesSeen: 2, DevicesAdded: 2, DevicesUpdated: 0, DevicesRemoved: 0, DevicesIgnored: 0));

        var result = await CreateHandler().Handle(
            new SyncOperatorDevicesCommand(op, "AUTOMATIC", "corr-1"), CancellationToken.None);

        Assert.That(result, Is.EqualTo(OperatorRunOutcome.Succeeded));
        _deviceSyncWriterMock.Verify(w => w.SynchronizeAsync(
            account.AccountId,
            op.OperatorId,
            It.Is<IEnumerable<SynchronizedDeviceDto>>(d => d.Count() == 2),
            "corr-1",
            "AUTOMATIC",
            true,
            false,
            It.IsAny<CancellationToken>()), Times.Once);
        // The Router is the single sync-run writer; it records exactly one SUCCEEDED run with the
        // counts Manager returned.
        _syncRunWriterMock.Verify(w => w.RecordAsync(
            It.Is<OperatorSyncRunDto>(r => r.Result == "SUCCEEDED"
                                            && r.DevicesSeen == 2
                                            && r.DevicesAdded == 2
                                            && r.CorrelationId == "corr-1"),
            It.IsAny<CancellationToken>()), Times.Once);
        // A successful sync is a connectivity observation: the derived Health status goes
        // HEALTHY without needing the background health loop (manual-sync-only accounts).
        _healthWriterMock.Verify(w => w.RecordAsync(
            It.Is<OperatorHealthCheckDto>(h => h.Status == "HEALTHY"
                                                && h.CheckType == "DEVICE_SYNC"
                                                && h.OperatorId == op.OperatorId
                                                && h.ErrorCode == null
                                                && h.CorrelationId == "corr-1"),
            It.IsAny<CancellationToken>()), Times.Once);
        _alertWriterMock.Verify(w => w.RecordAsync(It.IsAny<AlertEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
        _alertWriterMock.Verify(w => w.ResolveAsync(account.AccountId, "Operator", op.OperatorId.ToString(),
            It.Is<IReadOnlyCollection<string>>(t => t.Single() == "GpsOperatorDeviceSyncFailed"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_ResetDeviceCatalog_PassesTheResetFlagToManager()
    {
        var op = OperatorWith(TestCredentialTokenVm);
        var account = EnabledAccount(op.AccountId);
        var devices = new[]
        {
            new DeviceVm(Guid.NewGuid(), 1, "S1", "Device 1", 0, 0, "Dev1", "hash", "ACTIVE")
        };
        _readerMock.Setup(r => r.GetDevicesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(devices);

        var result = await CreateHandler().Handle(
            new SyncOperatorDevicesCommand(op, "MANUAL", "corr-reset", ResetDeviceCatalog: true),
            CancellationToken.None);

        Assert.That(result, Is.EqualTo(OperatorRunOutcome.Succeeded));
        _deviceSyncWriterMock.Verify(w => w.SynchronizeAsync(
            account.AccountId,
            op.OperatorId,
            It.Is<IEnumerable<SynchronizedDeviceDto>>(d => d.Single().Serial == "S1"),
            "corr-reset",
            "MANUAL",
            true,
            true,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_AdapterFailure_RecordsFailedRunAndRaisesAlert()
    {
        var op = OperatorWith(TestCredentialTokenVm);
        var account = EnabledAccount(op.AccountId);
        _readerMock.Setup(r => r.GetDevicesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var result = await CreateHandler().Handle(
            new SyncOperatorDevicesCommand(op, "MANUAL"), CancellationToken.None);

        Assert.That(result, Is.EqualTo(OperatorRunOutcome.Failed));
        _deviceSyncWriterMock.Verify(w => w.SynchronizeAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IEnumerable<SynchronizedDeviceDto>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        _syncRunWriterMock.Verify(w => w.RecordAsync(
            It.Is<OperatorSyncRunDto>(r => r.Result == "FAILED"
                                            && r.ErrorCode == "InvalidOperationException"
                                            && r.ErrorMessage == "boom"),
            It.IsAny<CancellationToken>()), Times.Once);
        _alertWriterMock.Verify(w => w.RecordAsync(
            It.Is<AlertEventDto>(a => a.EventType == "GpsOperatorDeviceSyncFailed"
                                       && a.Severity == "Warning"
                                       && a.DeduplicationKey.StartsWith($"device-sync-failed:{op.OperatorId}")),
            It.IsAny<CancellationToken>()), Times.Once);
        // An unreachable provider is an OFFLINE observation with the failure detail.
        _healthWriterMock.Verify(w => w.RecordAsync(
            It.Is<OperatorHealthCheckDto>(h => h.Status == "OFFLINE"
                                                && h.CheckType == "DEVICE_SYNC"
                                                && h.ErrorCode == "InvalidOperationException"
                                                && h.ErrorMessage == "boom"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_NoDevicesReturned_DelegatesEmptyCatalogToManager()
    {
        var op = OperatorWith(TestCredentialTokenVm);
        var account = EnabledAccount(op.AccountId);
        _readerMock.Setup(r => r.GetDevicesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateHandler().Handle(
            new SyncOperatorDevicesCommand(op, "AUTOMATIC"), CancellationToken.None);

        Assert.That(result, Is.EqualTo(OperatorRunOutcome.Succeeded));
        _deviceSyncWriterMock.Verify(w => w.SynchronizeAsync(
            account.AccountId,
            op.OperatorId,
            It.Is<IEnumerable<SynchronizedDeviceDto>>(d => !d.Any()),
            It.IsAny<string>(),
            "AUTOMATIC",
            true,
            false,
            It.IsAny<CancellationToken>()), Times.Once);
        // Even an empty catalog produces exactly one SUCCEEDED run, recorded by the Router.
        _syncRunWriterMock.Verify(w => w.RecordAsync(
            It.Is<OperatorSyncRunDto>(r => r.Result == "SUCCEEDED"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // The worker folds unchanged automatic records
    private ISyncTelemetryRecorder WorkerRecorder() => new TrackHub.Router.Application.Sync.FoldingSyncTelemetryRecorder(
        new TrackHub.Router.Application.Sync.SyncRecordLedger(), TimeProvider.System,
        new TrackHub.Router.Application.Sync.DirectSyncTelemetryRecorder(_syncRunWriterMock.Object, _healthWriterMock.Object, _alertWriterMock.Object),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<TrackHub.Router.Application.Sync.FoldingSyncTelemetryRecorder>.Instance);

    private async Task SyncThreeTimesInTheWorkerAsync(string trigger, DeviceSyncCountsVm counts)
    {
        var op = OperatorWith(TestCredentialTokenVm) with { HealthStatus = "HEALTHY" };
        _readerMock.Setup(r => r.GetDevicesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DeviceVm(Guid.NewGuid(), 1, "S1", "Device 1", 0, 0, "Dev1", "hash", "ACTIVE")]);
        _deviceSyncWriterMock.Setup(w => w.SynchronizeAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IEnumerable<SynchronizedDeviceDto>>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(counts);
        var handler = CreateHandler(WorkerRecorder());

        for (var i = 0; i < 3; i++)
        {
            await handler.Handle(new SyncOperatorDevicesCommand(op, trigger), CancellationToken.None);
        }
    }

    [TestCase("AUTOMATIC", 1)]
    [TestCase("MANUAL", 3)]
    public async Task Handle_InTheWorker_WritesUnchangedAutomaticSyncsOnce_AndEveryManualSync(string trigger, int written)
    {
        await SyncThreeTimesInTheWorkerAsync(trigger, new DeviceSyncCountsVm(DevicesSeen: 1, DevicesAdded: 0, DevicesUpdated: 1, DevicesRemoved: 0, DevicesIgnored: 0));

        _syncRunWriterMock.Verify(w => w.RecordAsync(It.IsAny<OperatorSyncRunDto>(), It.IsAny<CancellationToken>()), Times.Exactly(written));
        _healthWriterMock.Verify(w => w.RecordAsync(It.IsAny<OperatorHealthCheckDto>(), It.IsAny<CancellationToken>()), Times.Exactly(written));
        _alertWriterMock.Verify(w => w.ResolveAsync(It.IsAny<Guid>(), "Operator", It.IsAny<string>(),
            It.Is<IReadOnlyCollection<string>>(t => t.Single() == "GpsOperatorDeviceSyncFailed"), It.IsAny<CancellationToken>()), Times.Exactly(written));
        _deviceSyncWriterMock.Verify(w => w.SynchronizeAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IEnumerable<SynchronizedDeviceDto>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Test]
    public async Task Handle_InTheWorker_WritesEveryAutomaticSyncThatChangesDevices()
    {
        await SyncThreeTimesInTheWorkerAsync("AUTOMATIC", new DeviceSyncCountsVm(DevicesSeen: 1, DevicesAdded: 1, DevicesUpdated: 0, DevicesRemoved: 0, DevicesIgnored: 0));

        _syncRunWriterMock.Verify(w => w.RecordAsync(It.Is<OperatorSyncRunDto>(r => r.DevicesAdded == 1 && r.Attempts == 1), It.IsAny<CancellationToken>()), Times.Exactly(3));
        _healthWriterMock.Verify(w => w.RecordAsync(It.IsAny<OperatorHealthCheckDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}

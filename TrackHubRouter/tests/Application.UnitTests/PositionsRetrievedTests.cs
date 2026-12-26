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
using Microsoft.Extensions.Logging;
using Moq;
using TrackHub.Router.Application.DevicePositions.Events;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.UnitTests.DevicePositions.Events;

[TestFixture]
public class PositionsRetrievedTests : TestsContext
{
    private static PositionsRetrieved.Notification.EventHandler CreateHandler(
        Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter> positionWriterMock,
        Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter> geofenceWriterMock,
        Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter> syncRunMock,
        Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter> alertMock,
        Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>? tripWriterMock = null,
        TrackHub.Router.Domain.Interfaces.Manager.ISyncTelemetryRecorder? recorder = null)
    {
        // Enrichment disabled in tests: budget 0 keeps the geocoder out of the write path.
        var geocodingMock = new Mock<TrackHub.Router.Domain.Interfaces.Geocoding.IReverseGeocodingService>();
        geocodingMock.Setup(x => x.GetEnrichmentBudgetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(0);
        var historyMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionHistorySystemWriter>();
        return new(positionWriterMock.Object, geofenceWriterMock.Object,
            (tripWriterMock ?? new Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>()).Object,
            recorder ?? new TrackHub.Router.Application.Sync.DirectSyncTelemetryRecorder(syncRunMock.Object, Mock.Of<TrackHub.Router.Domain.Interfaces.Manager.IOperatorHealthCheckSystemWriter>(), alertMock.Object),
            alertMock.Object,
            geocodingMock.Object,
            historyMock.Object,
            Mock.Of<ILogger<PositionsRetrieved.Notification.EventHandler>>());
    }

    private static PositionsRetrieved.Notification BuildNotification(IEnumerable<PositionVm> positions, AccountSettingsVm account)
    {
        var op = new OperatorVm(Guid.NewGuid(), 1, account.AccountId, null);
        return new PositionsRetrieved.Notification(positions, account, op, DateTimeOffset.UtcNow, "AUTOMATIC", Guid.NewGuid().ToString());
    }

    [Test]
    public async Task EventHandler_CallsPositionWriterAndGeofenceWhenEnabled_AndRecordsSucceededRun()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, true, true);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        geofenceWriterMock.Setup(x => x.ProcessPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TrackHub.Router.Domain.Models.GeofenceProcessingResultVm(0, 1, 0));

        await handler.Handle(notification, CancellationToken.None);

        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(
            It.Is<IEnumerable<PositionVm>>(p => p.Single().TransporterId == positions[0].TransporterId),
            It.IsAny<CancellationToken>()), Times.Once);
        geofenceWriterMock.Verify(x => x.ProcessPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()), Times.Once);
        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "SUCCEEDED" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.RecordAsync(It.IsAny<AlertEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
        alertMock.Verify(x => x.ResolveAsync(account.AccountId, "Operator", It.IsAny<string>(),
            It.Is<IReadOnlyCollection<string>>(t => t.Single() == "GpsOperatorPositionSyncFailed"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_RecordsFailedRunAndAlert_WhenPositionWriterThrows()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, true, true);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        await Assert.DoesNotThrowAsync(async () => await handler.Handle(notification, CancellationToken.None));

        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "FAILED" && d.ErrorCode == "InvalidOperationException"), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.RecordAsync(It.Is<AlertEventDto>(a => a.EventType == "GpsOperatorPositionSyncFailed"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_RecordsFailedRunAndAlert_WhenProviderErrorProvided()
    {
        // A provider position-fetch that threw is carried on the notification as
        // ProviderErrorCode. It must be recorded as a FAILED run (not a silent
        // SUCCEEDED/read=0) and raise the sync-failed alert, even with zero positions.
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, true, true);
        var op = new OperatorVm(Guid.NewGuid(), 1, account.AccountId, null);
        var notification = new PositionsRetrieved.Notification(
            [],
            account,
            op,
            DateTimeOffset.UtcNow,
            "AUTOMATIC",
            Guid.NewGuid().ToString(),
            ProviderErrorCode: "HttpRequestException",
            ProviderErrorMessage: "provider unreachable");

        await Assert.DoesNotThrowAsync(async () => await handler.Handle(notification, CancellationToken.None));

        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "FAILED" && d.ErrorCode == "HttpRequestException"), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.RecordAsync(It.Is<AlertEventDto>(a => a.EventType == "GpsOperatorPositionSyncFailed"), It.IsAny<CancellationToken>()), Times.Once);
        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EventHandler_StoresWhatWasRead_AndRecordsPartialRun_WhenTheProviderReadWasPartial()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);
        var op = new OperatorVm(Guid.NewGuid(), 1, account.AccountId, null);
        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var notification = new PositionsRetrieved.Notification(
            positions,
            account,
            op,
            DateTimeOffset.UtcNow,
            "AUTOMATIC",
            Guid.NewGuid().ToString(),
            ProviderErrorCode: "ProviderDeviceReadFailed",
            ProviderErrorMessage: "1 of 2 device position reads failed: timeout");
        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await handler.Handle(notification, CancellationToken.None);

        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()), Times.Once);
        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d =>
            d.Result == "PARTIALLY_SUCCEEDED" && d.ErrorCode == "ProviderDeviceReadFailed" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_GeofenceFailureDoesNotFailRun_WhenPositionsStored()
    {
        // A Geofencing outage after a successful position write
        // must not flip the run to FAILED nor raise a false alert — positions were stored.
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, true, true);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        geofenceWriterMock.Setup(x => x.ProcessPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("geofencing down"));

        await Assert.DoesNotThrowAsync(async () => await handler.Handle(notification, CancellationToken.None));

        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "SUCCEEDED" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.RecordAsync(It.IsAny<AlertEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EventHandler_CallsTripWriter_WhenTripManagementEnabled()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();
        var tripWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock, tripWriterMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, GeofencingEnabled: false, TripManagementEnabled: true);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        tripWriterMock.Setup(x => x.ProcessTripPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TripProcessingResultVm(1, 1, 0, 0));

        await handler.Handle(notification, CancellationToken.None);

        tripWriterMock.Verify(x => x.ProcessTripPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()), Times.Once);
        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "SUCCEEDED" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_DoesNotCallTripWriter_WhenTripManagementDisabled()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();
        var tripWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock, tripWriterMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, GeofencingEnabled: true, TripManagementEnabled: false);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await handler.Handle(notification, CancellationToken.None);

        tripWriterMock.Verify(x => x.ProcessTripPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        geofenceWriterMock.Verify(x => x.ProcessPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_TripFeedFailureDoesNotFailRun_WhenPositionsStored()
    {
        // Mirrors the geofence isolation guarantee: a TripManagement outage
        // after a successful position write must not flip the run to FAILED nor raise an alert.
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();
        var tripWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock, tripWriterMock);

        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, GeofencingEnabled: false, TripManagementEnabled: true);
        var notification = BuildNotification(positions, account);

        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        tripWriterMock.Setup(x => x.ProcessTripPositionsAsync(It.IsAny<IEnumerable<PositionVm>>(), account.AccountId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("trip management down"));

        await Assert.DoesNotThrowAsync(async () => await handler.Handle(notification, CancellationToken.None));

        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "SUCCEEDED" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.RecordAsync(It.IsAny<AlertEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EventHandler_WritesFreshProjectionFirstThenReUpsertsEnrichedAddresses()
    {
        // The fresh projection is written BEFORE reverse-geocoding
        // (so geocoding's fleet-wide throttle cannot delay position storage); enrichment then
        // resolves the blank address and re-upserts only the changed projection.
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();
        var historyMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionHistorySystemWriter>();

        var geocodingMock = new Mock<TrackHub.Router.Domain.Interfaces.Geocoding.IReverseGeocodingService>();
        geocodingMock.Setup(x => x.GetEnrichmentBudgetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(5);
        geocodingMock.Setup(x => x.TryResolveAsync(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AddressVm("Resolved St 123", "Bogota", "DC", "CO"));

        var handler = new PositionsRetrieved.Notification.EventHandler(
            positionWriterMock.Object, geofenceWriterMock.Object,
            new Mock<TrackHub.Router.Domain.Interfaces.Trip.ITripPositionWriter>().Object,
            new TrackHub.Router.Application.Sync.DirectSyncTelemetryRecorder(syncRunMock.Object, Mock.Of<TrackHub.Router.Domain.Interfaces.Manager.IOperatorHealthCheckSystemWriter>(), alertMock.Object),
            alertMock.Object,
            geocodingMock.Object, historyMock.Object,
            Mock.Of<ILogger<PositionsRetrieved.Notification.EventHandler>>());

        // Provider supplied NO address → enrichment resolves it.
        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 1, Longitude = 1, Address = null } };
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);
        var notification = BuildNotification(positions, account);

        await handler.Handle(notification, CancellationToken.None);

        // Fresh write + enriched re-upsert.
        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        // The re-upsert carried the resolved address.
        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(
            It.Is<IEnumerable<PositionVm>>(ps => ps.Any(p => p.Address == "Resolved St 123")),
            It.IsAny<CancellationToken>()), Times.Once);
        // Still a clean SUCCEEDED run.
        syncRunMock.Verify(x => x.RecordAsync(It.Is<OperatorSyncRunDto>(d => d.Result == "SUCCEEDED" && d.PositionsAccepted == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EventHandler_RecordsRequestedTriggerType()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var geofenceWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();

        var handler = CreateHandler(positionWriterMock, geofenceWriterMock, syncRunMock, alertMock);
        var account = new AccountSettingsVm(Guid.NewGuid(), 10, false, false);
        var op = new OperatorVm(Guid.NewGuid(), 1, account.AccountId, null);
        var notification = new PositionsRetrieved.Notification(
            [],
            account,
            op,
            DateTimeOffset.UtcNow,
            "MANUAL",
            "corr-42");

        await handler.Handle(notification, CancellationToken.None);

        syncRunMock.Verify(x => x.RecordAsync(
            It.Is<OperatorSyncRunDto>(d => d.TriggerType == "MANUAL" && d.CorrelationId == "corr-42"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // The worker folds unchanged automatic records
    [Test]
    public async Task EventHandler_InTheWorker_WritesUnchangedRunsOnce_AndAFailureAndItsRecoveryAtOnce()
    {
        var positionWriterMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IPositionWriter>();
        var syncRunMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IOperatorSyncRunWriter>();
        var alertMock = new Mock<TrackHub.Router.Domain.Interfaces.Manager.IAlertEventWriter>();
        var written = new List<OperatorSyncRunDto>();
        syncRunMock.Setup(x => x.RecordAsync(It.IsAny<OperatorSyncRunDto>(), It.IsAny<CancellationToken>()))
            .Callback<OperatorSyncRunDto, CancellationToken>((run, _) => written.Add(run));
        var recorder = new TrackHub.Router.Application.Sync.FoldingSyncTelemetryRecorder(
            new TrackHub.Router.Application.Sync.SyncRecordLedger(), TimeProvider.System,
            new TrackHub.Router.Application.Sync.DirectSyncTelemetryRecorder(syncRunMock.Object, Mock.Of<TrackHub.Router.Domain.Interfaces.Manager.IOperatorHealthCheckSystemWriter>(), alertMock.Object),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<TrackHub.Router.Application.Sync.FoldingSyncTelemetryRecorder>.Instance);
        var handler = CreateHandler(positionWriterMock, new Mock<TrackHub.Router.Domain.Interfaces.Geofence.IGeofenceWriter>(), syncRunMock, alertMock, recorder: recorder);
        var positions = new[] { new PositionVm { TransporterId = Guid.NewGuid(), DeviceDateTime = DateTimeOffset.UtcNow, Latitude = 4.65, Longitude = -74.05 } };
        var notification = BuildNotification(positions, new AccountSettingsVm(Guid.NewGuid(), 10, false, false));
        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        for (var i = 0; i < 3; i++)
        {
            await handler.Handle(notification, CancellationToken.None);
        }
        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        await handler.Handle(notification, CancellationToken.None);
        positionWriterMock.Setup(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await handler.Handle(notification, CancellationToken.None);

        Assert.That(written.Select(run => (run.Result, run.Attempts, run.PositionsAccepted)), Is.EqualTo(new[]
        {
            ("SUCCEEDED", 1, 1),
            ("SUCCEEDED", 2, 2),
            ("FAILED", 1, 0),
            ("SUCCEEDED", 1, 1),
        }));
        positionWriterMock.Verify(x => x.AddOrUpdatePositionAsync(It.IsAny<IEnumerable<PositionVm>>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
        alertMock.Verify(x => x.RecordAsync(It.Is<AlertEventDto>(a => a.EventType == "GpsOperatorPositionSyncFailed"), It.IsAny<CancellationToken>()), Times.Once);
        alertMock.Verify(x => x.ResolveAsync(It.IsAny<Guid>(), "Operator", It.IsAny<string>(),
            It.Is<IReadOnlyCollection<string>>(t => t.Single() == "GpsOperatorPositionSyncFailed"), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}

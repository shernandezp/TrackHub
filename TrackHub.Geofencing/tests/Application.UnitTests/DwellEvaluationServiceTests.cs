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

using Microsoft.Extensions.Logging;
using TrackHub.Geofencing.Application.GeofenceEvents.Services;
using TrackHub.Geofencing.Domain.Interfaces;
using TrackHub.Geofencing.Domain.Records;

namespace TrackHub.Geofencing.Application.UnitTests.GeofenceEvents.Services;

[TestFixture]
public class DwellEvaluationServiceTests
{
    private Mock<IGeofenceEventReader> _geofenceEventReaderMock = null!;
    private Mock<IGeofenceEventWriter> _geofenceEventWriterMock = null!;
    private Mock<IAlertEmitter> _alertEmitterMock = null!;
    private Mock<IBackgroundJobRunRecorder> _jobRunRecorderMock = null!;

    [SetUp]
    public void SetUp()
    {
        _geofenceEventReaderMock = new Mock<IGeofenceEventReader>();
        _geofenceEventWriterMock = new Mock<IGeofenceEventWriter>();
        _alertEmitterMock = new Mock<IAlertEmitter>();
        _jobRunRecorderMock = new Mock<IBackgroundJobRunRecorder>();
    }

    private DwellEvaluationService CreateService() => new(
        _geofenceEventReaderMock.Object,
        _geofenceEventWriterMock.Object,
        _alertEmitterMock.Object,
        _jobRunRecorderMock.Object,
        Mock.Of<ILogger<DwellEvaluationService>>());

    // An on-time vehicle by default: its last fix was processed the instant it was taken.
    private static DwellAlertCandidateVm Candidate(
        DateTimeOffset eventDateTime,
        int? thresholdMinutes,
        DateTimeOffset? departure = null,
        DateTimeOffset? outsideSince = null,
        DateTimeOffset? lastFixAt = null,
        DateTimeOffset? lastFixProcessedAt = null)
    {
        var fix = lastFixAt ?? eventDateTime;
        return new(
            GeofenceEventId: Guid.NewGuid(),
            AccountId: Guid.NewGuid(),
            TransporterId: Guid.NewGuid(),
            GeofenceId: Guid.NewGuid(),
            GeofenceName: "Zone",
            GeofenceType: 1,
            EventDateTime: eventDateTime,
            DepartureTimestamp: departure,
            OutsideSinceAt: outsideSince,
            Latitude: 10.0,
            Longitude: 20.0,
            DwellThresholdMinutes: thresholdMinutes,
            LastFixAt: fix,
            LastFixProcessedAt: lastFixProcessedAt ?? fix);
    }

    private void Returns(params DwellAlertCandidateVm[] candidates)
        => _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates);

    [Test]
    public async Task EvaluateDwellAsync_LateDataBehindTheThreshold_DoesNotEmit()
    {
        // Entered 31 days ago by fix time, processed now: the vehicle's own clock has not moved.
        var entered = DateTimeOffset.UtcNow.AddDays(-31);
        var candidate = Candidate(entered, 60, lastFixAt: entered, lastFixProcessedAt: DateTimeOffset.UtcNow);
        Returns(candidate);

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.Zero);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EvaluateDwellAsync_LateDataPastTheThreshold_EmitsAtTheCrossingOnTheVehicleTimeline()
    {
        var entered = DateTimeOffset.UtcNow.AddDays(-31);
        var candidate = Candidate(entered, 60, lastFixAt: entered.AddHours(2), lastFixProcessedAt: DateTimeOffset.UtcNow);
        Returns(candidate);

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.EqualTo(1));
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.Is<GeofenceAlertDto>(a => a.OccurredAt == entered.AddMinutes(60)
                && a.DwellSeconds >= 7200 && a.DwellSeconds < 7260),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EvaluateDwellAsync_SeenOutsideBeforeTheThreshold_DoesNotEmit()
    {
        var entered = DateTimeOffset.UtcNow.AddHours(-3);
        Returns(Candidate(entered, 60, outsideSince: entered.AddMinutes(30), lastFixAt: entered.AddMinutes(30)));

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.Zero);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EvaluateDwellAsync_ClosedVisitPastTheThreshold_EmitsWithItsExitAndStamps()
    {
        var entered = DateTimeOffset.UtcNow.AddDays(-31);
        var departure = entered.AddHours(5);
        var candidate = Candidate(entered, 60, departure: departure, lastFixAt: departure, lastFixProcessedAt: DateTimeOffset.UtcNow);
        Returns(candidate);

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.EqualTo(1));
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.Is<GeofenceAlertDto>(a => a.OccurredAt == entered.AddMinutes(60) && a.ExitedAt == departure && a.DwellSeconds == 5 * 3600),
            It.IsAny<CancellationToken>()), Times.Once);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(candidate.GeofenceEventId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EvaluateDwellAsync_ClosedVisitShortOfTheThresholdOrWithoutOne_StampsWithoutEmitting()
    {
        var entered = DateTimeOffset.UtcNow.AddHours(-3);
        var shortVisit = Candidate(entered, 60, departure: entered.AddMinutes(59));
        var noThreshold = Candidate(entered, null, departure: entered.AddHours(2));
        Returns(shortVisit, noThreshold);

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.Zero);
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(It.IsAny<GeofenceAlertDto>(), It.IsAny<CancellationToken>()), Times.Never);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(shortVisit.GeofenceEventId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(noThreshold.GeofenceEventId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EvaluateDwellAsync_CandidatePastThreshold_EmitsStampsAndRecordsRun()
    {
        // Arrange
        var candidate = Candidate(DateTimeOffset.UtcNow.AddMinutes(-120), thresholdMinutes: 60);
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([candidate]);

        var service = CreateService();

        // Act
        var alerted = await service.EvaluateDwellAsync(CancellationToken.None);

        // Assert
        Assert.That(alerted, Is.EqualTo(1));
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.Is<GeofenceAlertDto>(a => a.GeofenceEventId == candidate.GeofenceEventId
                && a.OccurredAt == candidate.EventDateTime.AddMinutes(60)), It.IsAny<CancellationToken>()), Times.Once);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(candidate.GeofenceEventId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
        _jobRunRecorderMock.Verify(r => r.RecordAsync(
            DwellEvaluationService.JobKey, It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // The guard is `EventDateTime + threshold > now -> skip`, so the threshold is inclusive: a visit
    // whose elapsed time has just reached it alerts. Cases two hours away from the line pass even
    // with the comparison deleted; these sit one minute short of it and exactly on it.

    [Test]
    public async Task EvaluateDwellAsync_OneMinuteShortOfTheThreshold_DoesNotEmit()
    {
        // Arrange
        var candidate = Candidate(DateTimeOffset.UtcNow.AddMinutes(-59), thresholdMinutes: 60);
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([candidate]);

        // Act
        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        // Assert
        Assert.That(alerted, Is.Zero);
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.IsAny<GeofenceAlertDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EvaluateDwellAsync_ExactlyAtTheThreshold_Emits()
    {
        // Arrange
        var candidate = Candidate(DateTimeOffset.UtcNow.AddMinutes(-60), thresholdMinutes: 60);
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([candidate]);

        // Act
        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        // Assert
        Assert.That(alerted, Is.EqualTo(1));
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.IsAny<GeofenceAlertDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task EvaluateDwellAsync_EvaluatesEachCandidateAgainstItsOwnThreshold()
    {
        // A mixed batch: only the candidate whose own elapsed time reaches its own threshold may
        // alert. A single shared comparison would let both through or hold both back.
        var due = Candidate(DateTimeOffset.UtcNow.AddMinutes(-30), thresholdMinutes: 20);
        var notDue = Candidate(DateTimeOffset.UtcNow.AddMinutes(-30), thresholdMinutes: 45);
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([due, notDue]);

        var alerted = await CreateService().EvaluateDwellAsync(CancellationToken.None);

        Assert.That(alerted, Is.EqualTo(1));
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.Is<GeofenceAlertDto>(a => a.GeofenceEventId == due.GeofenceEventId), It.IsAny<CancellationToken>()), Times.Once);
        _alertEmitterMock.Verify(e => e.EmitGeofenceDwellExceededAsync(
            It.Is<GeofenceAlertDto>(a => a.GeofenceEventId == notDue.GeofenceEventId), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EvaluateDwellAsync_EmitterThrows_DoesNotStamp_ReturnsZero_NoRun()
    {
        // Arrange
        var candidate = Candidate(DateTimeOffset.UtcNow.AddMinutes(-120), thresholdMinutes: 60);
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([candidate]);
        _alertEmitterMock.Setup(e => e.EmitGeofenceDwellExceededAsync(It.IsAny<GeofenceAlertDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("emit boom"));

        var service = CreateService();

        // Act
        var alerted = await service.EvaluateDwellAsync(CancellationToken.None);

        // Assert
        Assert.That(alerted, Is.Zero);
        _geofenceEventWriterMock.Verify(w => w.StampDwellAlertedAsync(It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        _jobRunRecorderMock.Verify(r => r.RecordAsync(
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EvaluateDwellAsync_NoCandidates_DoesNotRecordRun()
    {
        // Arrange
        _geofenceEventReaderMock.Setup(r => r.GetDwellAlertCandidatesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = CreateService();

        // Act
        var alerted = await service.EvaluateDwellAsync(CancellationToken.None);

        // Assert
        Assert.That(alerted, Is.Zero);
        _jobRunRecorderMock.Verify(r => r.RecordAsync(
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TrackHub.Router.Application.Sync;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Domain.Models;

namespace Application.UnitTests;

[TestFixture]
public class FoldingSyncTelemetryRecorderTests
{
    private const string FailedEvent = "GpsOperatorPositionSyncFailed";
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Operator = Guid.NewGuid();

    private Clock _clock = null!;
    private SyncRecordLedger _ledger = null!;
    private FoldingSyncTelemetryRecorder _recorder = null!;
    private Mock<IAlertEventWriter> _alerts = null!;
    private List<OperatorSyncRunDto> _runs = null!;
    private List<OperatorHealthCheckDto> _checks = null!;
    private bool _telemetryDown;

    [SetUp]
    public void SetUp()
    {
        _clock = new Clock(Start);
        _ledger = new SyncRecordLedger();
        _runs = [];
        _checks = [];
        _telemetryDown = false;

        var runWriter = new Mock<IOperatorSyncRunWriter>();
        runWriter.Setup(x => x.RecordAsync(It.IsAny<OperatorSyncRunDto>(), It.IsAny<CancellationToken>()))
            .Returns<OperatorSyncRunDto, CancellationToken>((run, _) => Write(_runs, run));
        var healthWriter = new Mock<IOperatorHealthCheckSystemWriter>();
        healthWriter.Setup(x => x.RecordAsync(It.IsAny<OperatorHealthCheckDto>(), It.IsAny<CancellationToken>()))
            .Returns<OperatorHealthCheckDto, CancellationToken>((check, _) => Write(_checks, check));
        _alerts = new Mock<IAlertEventWriter>();

        _recorder = new FoldingSyncTelemetryRecorder(
            _ledger,
            _clock,
            new DirectSyncTelemetryRecorder(runWriter.Object, healthWriter.Object, _alerts.Object),
            NullLogger<FoldingSyncTelemetryRecorder>.Instance);
    }

    [Test]
    public async Task FirstRunAfterStart_IsWrittenAtOnce()
    {
        await RecordAsync(Run());

        Assert.That(_runs, Has.Count.EqualTo(1));
        Assert.That(_runs[0].Attempts, Is.EqualTo(1));
    }

    [Test]
    public async Task UnchangedRuns_AreNotWritten()
    {
        await RecordAsync(Run());

        for (var i = 0; i < 5; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(6));
            await RecordAsync(Run());
        }

        Assert.That(_runs, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task AfterAnHour_OneSummaryCarriesTheFoldedRuns()
    {
        await RecordAsync(Run());
        OperatorSyncRunDto latest = default;
        for (var i = 0; i < 10; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(6));
            latest = Run(read: 10, accepted: 9, rejected: 1);
            await RecordAsync(latest);
        }

        Assert.That(_runs, Has.Count.EqualTo(2));
        var summary = _runs[1];
        using (Assert.EnterMultipleScope())
        {
            Assert.That(summary.Attempts, Is.EqualTo(10));
            Assert.That(summary.PositionsRead, Is.EqualTo(100));
            Assert.That(summary.PositionsAccepted, Is.EqualTo(90));
            Assert.That(summary.PositionsRejected, Is.EqualTo(10));
            Assert.That(summary.StartedAt, Is.EqualTo(latest.StartedAt));
            Assert.That(summary.CompletedAt, Is.EqualTo(latest.CompletedAt));
            Assert.That(summary.CorrelationId, Is.EqualTo(latest.CorrelationId));
        }
    }

    [Test]
    public async Task ASummary_IsWrittenOnceAnHour()
    {
        await RecordAsync(Run());
        for (var i = 0; i < 240; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(6));
            await RecordAsync(Run());
        }

        Assert.That(_runs, Has.Count.EqualTo(25));
        Assert.That(_runs.Sum(run => run.Attempts), Is.EqualTo(241));
    }

    [Test]
    public async Task ResultChange_WritesThePendingSummaryThenTheNewRecord()
    {
        await RecordAsync(Run(read: 5));
        await RecordAsync(Run(read: 5));
        await RecordAsync(Run(read: 5));

        await RecordAsync(Run("FAILED", "HttpRequestException"));

        Assert.That(_runs.Select(run => (run.Result, run.Attempts, run.PositionsRead)), Is.EqualTo(new[]
        {
            ("SUCCEEDED", 1, 5),
            ("SUCCEEDED", 2, 10),
            ("FAILED", 1, 0),
        }));
    }

    [Test]
    public async Task ErrorCodeChange_IsWrittenAtOnce()
    {
        await RecordAsync(Run("FAILED", "HttpRequestException"));
        await RecordAsync(Run("FAILED", "HttpRequestException"));

        await RecordAsync(Run("FAILED", "TaskCanceledException"));

        Assert.That(_runs.Select(run => (run.ErrorCode, run.Attempts)), Is.EqualTo(new[]
        {
            ("HttpRequestException", 1),
            ("HttpRequestException", 1),
            ("TaskCanceledException", 1),
        }));
    }

    [TestCase(1, 0)]
    [TestCase(0, 1)]
    public async Task DeviceChange_IsWrittenAtOnceAfterThePendingSummary(int added, int removed)
    {
        await RecordAsync(Run(seen: 4, updated: 4), SyncRunKind.Device);
        await RecordAsync(Run(seen: 4, updated: 4), SyncRunKind.Device);

        await RecordAsync(Run(seen: 5, added: added, updated: 4, removed: removed), SyncRunKind.Device);

        Assert.That(_runs.Select(run => (run.DevicesSeen, run.Attempts)), Is.EqualTo(new[] { (4, 1), (4, 1), (5, 1) }));
    }

    [Test]
    public async Task DevicesSeenAgain_AreNotAChange()
    {
        for (var i = 0; i < 4; i++)
        {
            await RecordAsync(Run(seen: 4, updated: 4), SyncRunKind.Device);
        }

        Assert.That(_runs, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task PositionAndDeviceRuns_AreTrackedApart()
    {
        await RecordAsync(Run(), SyncRunKind.Position);
        await RecordAsync(Run(), SyncRunKind.Device);

        Assert.That(_runs, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task FailedSummaryWrite_KeepsTheCountsAndIsRetriedOnTheNextRun()
    {
        await RecordAsync(Run());
        await RecordAsync(Run(read: 3));
        _clock.Advance(TimeSpan.FromHours(1));

        _telemetryDown = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RecordAsync(Run(read: 3)));
        _telemetryDown = false;
        await RecordAsync(Run(read: 3));

        Assert.That(_runs, Has.Count.EqualTo(2));
        Assert.That((_runs[1].Attempts, _runs[1].PositionsRead), Is.EqualTo((3, 9)));
    }

    [Test]
    public async Task FailedChangeWrite_IsRetriedInOrderOnTheNextRun()
    {
        await RecordAsync(Run());
        await RecordAsync(Run());

        _telemetryDown = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RecordAsync(Run("FAILED", "HttpRequestException")));
        _telemetryDown = false;
        await RecordAsync(Run("FAILED", "HttpRequestException"));

        Assert.That(_runs.Select(run => (run.Result, run.Attempts)), Is.EqualTo(new[]
        {
            ("SUCCEEDED", 1),
            ("SUCCEEDED", 1),
            ("FAILED", 1),
        }));
    }

    [Test]
    public async Task Flush_WritesWhatIsPending()
    {
        await RecordAsync(Run());
        await RecordAsync(Run(read: 2));
        await RecordAsync(Run(read: 2));

        await _recorder.FlushAsync(CancellationToken.None);
        await _recorder.FlushAsync(CancellationToken.None);

        Assert.That(_runs, Has.Count.EqualTo(2));
        Assert.That((_runs[1].Attempts, _runs[1].PositionsRead), Is.EqualTo((2, 4)));
    }

    [Test]
    public async Task Flush_WhenTelemetryIsDown_KeepsTheCounts()
    {
        await RecordAsync(Run());
        await RecordAsync(Run());

        _telemetryDown = true;
        await Assert.DoesNotThrowAsync(() => _recorder.FlushAsync(CancellationToken.None));
        _telemetryDown = false;
        await _recorder.FlushAsync(CancellationToken.None);

        Assert.That(_runs, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ManualRuns_AreAlwaysWritten()
    {
        for (var i = 0; i < 3; i++)
        {
            await RecordAsync(Run(trigger: "MANUAL"), SyncRunKind.Device);
        }

        Assert.That(_runs, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task Health_FirstCheckIsWritten_ThenOneAnHour()
    {
        await CheckAsync(Check());
        for (var i = 0; i < 11; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(5));
            await CheckAsync(Check());
        }

        Assert.That(_checks, Has.Count.EqualTo(1));

        _clock.Advance(TimeSpan.FromMinutes(5));
        await CheckAsync(Check());

        Assert.That(_checks, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Health_IsTrackedPerOperator_NotPerCheckType()
    {
        await CheckAsync(Check(type: "PING"));
        await CheckAsync(Check(type: "DEVICE_SYNC"));

        Assert.That(_checks, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Health_StatusOrErrorCodeChange_IsWrittenAtOnce()
    {
        await CheckAsync(Check());
        await CheckAsync(Check("OFFLINE", "HttpRequestException"), knownStatus: "HEALTHY");
        await CheckAsync(Check("OFFLINE", "HttpRequestException"), knownStatus: "OFFLINE");
        await CheckAsync(Check("OFFLINE", "TaskCanceledException"), knownStatus: "OFFLINE");
        await CheckAsync(Check(), knownStatus: "OFFLINE");

        Assert.That(_checks.Select(check => (check.Status, check.ErrorCode)), Is.EqualTo(new[]
        {
            ("HEALTHY", (string?)null),
            ("OFFLINE", "HttpRequestException"),
            ("OFFLINE", "TaskCanceledException"),
            ("HEALTHY", null),
        }));
    }

    [Test]
    public async Task Health_StatusChangedByAnotherProcess_IsWritten()
    {
        await CheckAsync(Check());

        await CheckAsync(Check(), knownStatus: "OFFLINE");

        Assert.That(_checks, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Health_FailedWrite_IsRetriedOnTheNextCheck()
    {
        _telemetryDown = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => CheckAsync(Check()));
        _telemetryDown = false;

        await CheckAsync(Check());

        Assert.That(_checks, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Health_ManualCheck_IsAlwaysWritten()
    {
        await CheckAsync(Check(), trigger: "MANUAL");
        await CheckAsync(Check(), trigger: "MANUAL");

        Assert.That(_checks, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Health_RemembersTheLastAttempt_EvenWhenNothingIsWritten()
    {
        await CheckAsync(Check());
        _clock.Advance(TimeSpan.FromMinutes(5));
        await CheckAsync(Check());

        Assert.That(_checks, Has.Count.EqualTo(1));
        Assert.That(_ledger.LastHealthAttemptAt(Operator), Is.EqualTo(_clock.Now));
        Assert.That(_ledger.LastHealthAttemptAt(Guid.NewGuid()), Is.Null);
    }

    [Test]
    public async Task Resolve_IsSentOnTheFirstSuccessAndOnTheFirstSuccessAfterAFailure()
    {
        await SucceedAsync();
        await SucceedAsync();
        VerifyResolved(Times.Once());

        await RecordAsync(Run("FAILED", "HttpRequestException"));
        await SucceedAsync();
        await SucceedAsync();
        VerifyResolved(Times.Exactly(2));
    }

    [Test]
    public async Task Resolve_FailedCall_IsRetriedOnTheNextSuccess()
    {
        _alerts.SetupSequence(x => x.ResolveAsync(Account, "Operator", Operator.ToString(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"))
            .Returns(Task.CompletedTask);

        var run = Run();
        await RecordAsync(run);
        await Assert.ThrowsAsync<HttpRequestException>(() => _recorder.ResolveSyncAlertAsync(SyncRunKind.Position, run, FailedEvent, null, CancellationToken.None));
        await SucceedAsync();
        await SucceedAsync();

        VerifyResolved(Times.Exactly(2));
    }

    [Test]
    public async Task Resolve_IsSentAgain_AfterAManualSyncInAnotherProcess()
    {
        var manualSyncAt = Start.AddMinutes(30);
        await SucceedAsync(SyncRunKind.Device);
        _clock.Advance(TimeSpan.FromHours(1));
        await SucceedAsync(SyncRunKind.Device, manualSyncAt);
        _clock.Advance(TimeSpan.FromHours(1));
        await SucceedAsync(SyncRunKind.Device, manualSyncAt);

        VerifyResolved(Times.Exactly(2));
    }

    [Test]
    public async Task Resolve_IsSentOnceMore_WhenTheManualSyncMayStillBeRunning()
    {
        var manualSyncAt = Start.AddMinutes(59);
        await SucceedAsync(SyncRunKind.Device);
        _clock.Advance(TimeSpan.FromHours(1));
        await SucceedAsync(SyncRunKind.Device, manualSyncAt);
        _clock.Advance(TimeSpan.FromHours(1));
        await SucceedAsync(SyncRunKind.Device, manualSyncAt);
        _clock.Advance(TimeSpan.FromHours(1));
        await SucceedAsync(SyncRunKind.Device, manualSyncAt);

        VerifyResolved(Times.Exactly(3));
    }

    [Test]
    public async Task Resolve_ManualRun_IsAlwaysSent()
    {
        var run = Run(trigger: "MANUAL");

        await _recorder.ResolveSyncAlertAsync(SyncRunKind.Device, run, FailedEvent, null, CancellationToken.None);
        await _recorder.ResolveSyncAlertAsync(SyncRunKind.Device, run, FailedEvent, null, CancellationToken.None);

        VerifyResolved(Times.Exactly(2));
    }

    private Task Write<T>(List<T> written, T record)
    {
        if (_telemetryDown)
        {
            throw new HttpRequestException("down");
        }

        written.Add(record);
        return Task.CompletedTask;
    }

    private Task RecordAsync(OperatorSyncRunDto run, SyncRunKind kind = SyncRunKind.Position)
        => _recorder.RecordSyncRunAsync(kind, run, CancellationToken.None);

    private Task CheckAsync(OperatorHealthCheckDto check, string trigger = "AUTOMATIC", string? knownStatus = "HEALTHY")
        => _recorder.RecordHealthCheckAsync(check, trigger, knownStatus, CancellationToken.None);

    private async Task SucceedAsync(SyncRunKind kind = SyncRunKind.Position, DateTimeOffset? lastManualSyncAt = null)
    {
        var run = Run();
        await RecordAsync(run, kind);
        await _recorder.ResolveSyncAlertAsync(kind, run, FailedEvent, lastManualSyncAt, CancellationToken.None);
    }

    private void VerifyResolved(Times times)
        => _alerts.Verify(x => x.ResolveAsync(Account, "Operator", Operator.ToString(),
            It.Is<IReadOnlyCollection<string>>(types => types.Single() == FailedEvent), It.IsAny<CancellationToken>()), times);

    private OperatorSyncRunDto Run(
        string result = "SUCCEEDED", string? errorCode = null, string trigger = "AUTOMATIC",
        int read = 0, int accepted = 0, int rejected = 0, int seen = 0, int added = 0, int updated = 0, int removed = 0)
        => new(Account, Operator, trigger, result, _clock.Now, _clock.Now.AddSeconds(2),
            seen, added, updated, removed, 0, read, accepted, rejected, errorCode, errorCode, Guid.NewGuid().ToString());

    private OperatorHealthCheckDto Check(string status = "HEALTHY", string? errorCode = null, string type = "PING")
        => new(Account, Operator, type, status, 20, _clock.Now, _clock.Now.AddSeconds(1), errorCode, errorCode, 0, Guid.NewGuid().ToString());

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = now;

        public void Advance(TimeSpan by) => Now += by;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}

using TrackHub.Router.Domain.Constants;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.Sync;

public sealed class DirectSyncTelemetryRecorder(
    IOperatorSyncRunWriter runWriter,
    IOperatorHealthCheckSystemWriter healthWriter,
    IAlertEventWriter alertWriter) : ISyncTelemetryRecorder
{
    public Task RecordSyncRunAsync(SyncRunKind kind, OperatorSyncRunDto run, CancellationToken cancellationToken)
        => runWriter.RecordAsync(run, cancellationToken);

    public Task RecordHealthCheckAsync(OperatorHealthCheckDto check, string triggerType, string? knownStatus, CancellationToken cancellationToken)
        => healthWriter.RecordAsync(check, cancellationToken);

    public Task ResolveSyncAlertAsync(SyncRunKind kind, OperatorSyncRunDto run, string eventType, DateTimeOffset? lastManualSyncAt, CancellationToken cancellationToken)
        => alertWriter.ResolveAsync(run.AccountId, SyncRecordValues.OperatorResource, run.OperatorId.ToString(), [eventType], cancellationToken);
}

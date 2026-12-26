using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Domain.Interfaces.Manager;

// The one place a sync handler reports to. The implementation decides whether a record is written
// now, folded into a later summary or left out.
public interface ISyncTelemetryRecorder
{
    Task RecordSyncRunAsync(SyncRunKind kind, OperatorSyncRunDto run, CancellationToken cancellationToken);

    // knownStatus is the health status loaded with the operator.
    Task RecordHealthCheckAsync(OperatorHealthCheckDto check, string triggerType, string? knownStatus, CancellationToken cancellationToken);

    Task ResolveSyncAlertAsync(SyncRunKind kind, OperatorSyncRunDto run, string eventType, DateTimeOffset? lastManualSyncAt, CancellationToken cancellationToken);
}

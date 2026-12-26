using Microsoft.Extensions.Logging;
using TrackHub.Router.Domain.Constants;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.Sync;

public sealed class FoldingSyncTelemetryRecorder(
    SyncRecordLedger ledger,
    TimeProvider clock,
    DirectSyncTelemetryRecorder direct,
    ILogger<FoldingSyncTelemetryRecorder> logger) : ISyncTelemetryRecorder
{
    public static readonly TimeSpan WriteInterval = TimeSpan.FromHours(1);

    // A manual sync runs in the Router and may still be failing when the worker first sees its stamp.
    public static readonly TimeSpan ManualSyncSettleTime = TimeSpan.FromMinutes(5);

    public async Task RecordSyncRunAsync(SyncRunKind kind, OperatorSyncRunDto run, CancellationToken cancellationToken)
    {
        if (!IsAutomatic(run.TriggerType))
        {
            await direct.RecordSyncRunAsync(kind, run, cancellationToken);
            return;
        }

        var state = ledger.Runs(run.OperatorId, kind);
        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            if (run.Result == SyncRecordValues.FailedResult)
            {
                state.ResolveDue = true;
            }

            var signature = (run.Result, run.ErrorCode);
            if (state.Signature != signature || ChangedDevices(run))
            {
                CloseSummary(state);
                state.Unwritten.Enqueue(run);
                state.Signature = signature;
            }
            else
            {
                state.Summary = Fold(state.Summary, run);
            }

            await WriteAsync(state, kind, everything: false, cancellationToken);
        }
        finally
        {
            state.Gate.Release();
        }
    }

    public async Task RecordHealthCheckAsync(OperatorHealthCheckDto check, string triggerType, string? knownStatus, CancellationToken cancellationToken)
    {
        if (!IsAutomatic(triggerType))
        {
            await direct.RecordHealthCheckAsync(check, triggerType, knownStatus, cancellationToken);
            return;
        }

        var state = ledger.Health(check.OperatorId);
        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            state.LastAttemptAt = check.StartedAt;
            var signature = (check.Status, check.ErrorCode);
            var changedElsewhere = knownStatus is not null && !string.Equals(check.Status, knownStatus, StringComparison.OrdinalIgnoreCase);
            if (state.Signature == signature && !changedElsewhere && clock.GetUtcNow() - state.LastWriteAt < WriteInterval)
            {
                return;
            }

            await direct.RecordHealthCheckAsync(check, triggerType, knownStatus, cancellationToken);
            state.Signature = signature;
            state.LastWriteAt = clock.GetUtcNow();
        }
        finally
        {
            state.Gate.Release();
        }
    }

    public async Task ResolveSyncAlertAsync(SyncRunKind kind, OperatorSyncRunDto run, string eventType, DateTimeOffset? lastManualSyncAt, CancellationToken cancellationToken)
    {
        var state = IsAutomatic(run.TriggerType) ? ledger.Runs(run.OperatorId, kind) : null;
        if (state is { ResolveDue: false } && state.ManualSyncSeenAt == lastManualSyncAt)
        {
            return;
        }

        await direct.ResolveSyncAlertAsync(kind, run, eventType, lastManualSyncAt, cancellationToken);
        if (state is null)
        {
            return;
        }

        state.ResolveDue = false;
        if (lastManualSyncAt is null || run.StartedAt - lastManualSyncAt >= ManualSyncSettleTime)
        {
            state.ManualSyncSeenAt = lastManualSyncAt;
        }
    }

    public Task FlushAsync(CancellationToken cancellationToken)
        => Parallel.ForEachAsync(
            ledger.AllRuns,
            new ParallelOptions { MaxDegreeOfParallelism = OperatorSyncConcurrency.Default, CancellationToken = cancellationToken },
            async (entry, token) =>
            {
                var (key, state) = entry;
                await state.Gate.WaitAsync(token);
                try
                {
                    await WriteAsync(state, key.Kind, everything: true, token);
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Pending {Kind} sync records of operator {OperatorId} were not written.", key.Kind, key.OperatorId);
                }
                finally
                {
                    state.Gate.Release();
                }
            });

    private async Task WriteAsync(SyncRecordLedger.RunState state, SyncRunKind kind, bool everything, CancellationToken cancellationToken)
    {
        while (state.Unwritten.TryPeek(out var record))
        {
            await direct.RecordSyncRunAsync(kind, record, cancellationToken);
            state.Unwritten.Dequeue();
            state.LastWriteAt = clock.GetUtcNow();
        }

        if (state.Summary is { } summary && (everything || clock.GetUtcNow() - state.LastWriteAt >= WriteInterval))
        {
            await direct.RecordSyncRunAsync(kind, summary, cancellationToken);
            state.Summary = null;
            state.LastWriteAt = clock.GetUtcNow();
        }
    }

    private static void CloseSummary(SyncRecordLedger.RunState state)
    {
        if (state.Summary is { } summary)
        {
            state.Unwritten.Enqueue(summary);
            state.Summary = null;
        }
    }

    private static OperatorSyncRunDto Fold(OperatorSyncRunDto? summary, OperatorSyncRunDto run)
        => summary is { } pending
            ? run with
            {
                Attempts = pending.Attempts + run.Attempts,
                PositionsRead = pending.PositionsRead + run.PositionsRead,
                PositionsAccepted = pending.PositionsAccepted + run.PositionsAccepted,
                PositionsRejected = pending.PositionsRejected + run.PositionsRejected,
            }
            : run;

    private static bool ChangedDevices(OperatorSyncRunDto run)
        => run.DevicesAdded > 0 || run.DevicesRemoved > 0;

    private static bool IsAutomatic(string triggerType)
        => string.Equals(triggerType, SyncRecordValues.AutomaticTrigger, StringComparison.OrdinalIgnoreCase);
}

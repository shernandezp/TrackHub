using System.Collections.Concurrent;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.Sync;

// What the worker last wrote and what it still holds, per operator. Kept in memory: the worker is a
// single instance, and losing the current hour on a crash is accepted.
public sealed class SyncRecordLedger
{
    private readonly ConcurrentDictionary<(Guid OperatorId, SyncRunKind Kind), RunState> _runs = new();
    private readonly ConcurrentDictionary<Guid, HealthState> _health = new();

    public DateTimeOffset? LastHealthAttemptAt(Guid operatorId)
        => _health.TryGetValue(operatorId, out var state) ? state.LastAttemptAt : null;

    internal RunState Runs(Guid operatorId, SyncRunKind kind) => _runs.GetOrAdd((operatorId, kind), _ => new RunState());

    internal IReadOnlyCollection<KeyValuePair<(Guid OperatorId, SyncRunKind Kind), RunState>> AllRuns => [.. _runs];

    internal HealthState Health(Guid operatorId) => _health.GetOrAdd(operatorId, _ => new HealthState());

    internal sealed class RunState
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public (string Result, string? ErrorCode)? Signature { get; set; }
        public DateTimeOffset LastWriteAt { get; set; }
        public Queue<OperatorSyncRunDto> Unwritten { get; } = new();
        public OperatorSyncRunDto? Summary { get; set; }
        public bool ResolveDue { get; set; } = true;
        public DateTimeOffset? ManualSyncSeenAt { get; set; }
    }

    internal sealed class HealthState
    {
        private long _lastAttemptTicks;

        public SemaphoreSlim Gate { get; } = new(1, 1);
        public (string Status, string? ErrorCode)? Signature { get; set; }
        public DateTimeOffset LastWriteAt { get; set; }

        public DateTimeOffset? LastAttemptAt
        {
            get => Volatile.Read(ref _lastAttemptTicks) is var ticks and > 0 ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
            set => Volatile.Write(ref _lastAttemptTicks, value?.UtcTicks ?? 0);
        }
    }
}

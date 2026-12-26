using TrackHub.Telemetry.Domain.Enums;

namespace TrackHub.Telemetry.Domain.Records;

public readonly record struct OperatorSyncRunDto(
    Guid AccountId,
    Guid OperatorId,
    SyncTriggerType TriggerType,
    OperatorSyncResult Result,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int DevicesSeen,
    int DevicesAdded,
    int DevicesUpdated,
    int DevicesRemoved,
    int DevicesIgnored,
    int PositionsRead,
    int PositionsAccepted,
    int PositionsRejected,
    string? ErrorCode,
    string? ErrorMessage,
    string? CorrelationId,
    int Attempts = 1); // runs folded into this record

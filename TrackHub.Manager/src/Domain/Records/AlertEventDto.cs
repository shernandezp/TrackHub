namespace TrackHub.Manager.Domain.Records;

// OccurredAt dates the alert by its event; the processing time stays in Created.
public readonly record struct AlertEventDto(Guid AccountId, string EventType, string Severity, string SourceModule, string ResourceType, string ResourceId, string Status, string? PayloadJson, string DeduplicationKey, DateTimeOffset? OccurredAt = null);

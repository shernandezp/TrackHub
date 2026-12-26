namespace TrackHub.Telemetry.Infrastructure.TelemetryDB.Entities;

public sealed class BackgroundJobRun
{
    public Guid BackgroundJobRunId { get; set; }
    public string JobKey { get; set; } = string.Empty;
    public DateTimeOffset StartedAt { get; set; }
}

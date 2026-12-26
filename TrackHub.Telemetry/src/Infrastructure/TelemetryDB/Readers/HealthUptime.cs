namespace TrackHub.Telemetry.Infrastructure.TelemetryDB.Readers;

public static class HealthUptime
{
    // An unchanged status is confirmed at least once an hour; a longer silence is not measured.
    private static readonly TimeSpan StatusHold = TimeSpan.FromHours(2);

    public readonly record struct Sample(DateTimeOffset At, bool Healthy);

    public static double Percent(IReadOnlyList<Sample> samples, DateTimeOffset now)
    {
        double healthy = 0, measured = 0;
        for (var i = 0; i < samples.Count; i++)
        {
            var until = i + 1 < samples.Count ? samples[i + 1].At : now;
            var held = Math.Clamp((until - samples[i].At).TotalSeconds, 0, StatusHold.TotalSeconds);
            measured += held;
            healthy += samples[i].Healthy ? held : 0;
        }

        if (measured > 0)
        {
            return Math.Round(100d * healthy / measured, 2);
        }

        return samples.Count == 0 ? 0d : Math.Round(100d * samples.Count(s => s.Healthy) / samples.Count, 2);
    }
}

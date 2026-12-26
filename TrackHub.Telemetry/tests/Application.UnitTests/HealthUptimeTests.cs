using TrackHub.Telemetry.Infrastructure.TelemetryDB.Readers;

namespace TrackHub.Telemetry.Application.UnitTests;

[TestFixture]
public class HealthUptimeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private static HealthUptime.Sample At(double minutes, bool healthy = true) => new(Start.AddMinutes(minutes), healthy);

    [Test]
    public void HourlyRecordsAndFiveMinuteRecords_OfTheSameDay_GiveTheSameUptime()
    {
        var hourly = Enumerable.Range(0, 24).Select(hour => At(hour * 60)).ToList();
        var everyFiveMinutes = Enumerable.Range(0, 288).Select(check => At(check * 5)).ToList();
        var end = Start.AddHours(24);

        Assert.That(HealthUptime.Percent(hourly, end), Is.EqualTo(100));
        Assert.That(HealthUptime.Percent(everyFiveMinutes, end), Is.EqualTo(100));
    }

    [Test]
    public void ATenMinuteOutage_CountsAsTenMinutes_HoweverManyRecordsSurroundIt()
    {
        var samples = new List<HealthUptime.Sample> { At(0), At(60), At(90, healthy: false), At(100), At(160), At(220) };

        Assert.That(HealthUptime.Percent(samples, Start.AddMinutes(240)), Is.EqualTo(95.83));
    }

    [Test]
    public void ASilenceLongerThanTwoHours_IsNotMeasured()
    {
        var samples = new List<HealthUptime.Sample> { At(0, healthy: false), At(600) };

        Assert.That(HealthUptime.Percent(samples, Start.AddMinutes(660)), Is.EqualTo(33.33));
    }

    [Test]
    public void ASingleCheckThisInstant_IsItsOwnStatus()
        => Assert.That(HealthUptime.Percent([At(0)], Start), Is.EqualTo(100));

    [Test]
    public void NoChecks_IsZero()
        => Assert.That(HealthUptime.Percent([], Start), Is.Zero);
}

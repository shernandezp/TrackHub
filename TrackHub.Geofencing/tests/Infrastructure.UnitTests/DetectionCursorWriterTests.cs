using Microsoft.EntityFrameworkCore;
using TrackHub.Geofencing.Infrastructure.Entities;
using TrackHub.Geofencing.Infrastructure.Writers;

namespace TrackHub.Geofencing.Infrastructure.UnitTests;

public class DetectionCursorWriterTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid TransporterId = Guid.NewGuid();
    private static readonly DateTimeOffset LastFix = new(2026, 11, 20, 5, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _context = null!;

    [SetUp]
    public void SetUp()
        => _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [TearDown]
    public void TearDown() => _context.Dispose();

    private async Task AdvanceAsync(DateTimeOffset lastFixAt)
        => await new GeofenceEventWriter(_context).AdvanceDetectionCursorsAsync(
            AccountId, new Dictionary<Guid, DateTimeOffset> { [TransporterId] = lastFixAt }, CancellationToken.None);

    private async Task<TransporterDetectionCursor> CursorAsync()
        => await _context.TransporterDetectionCursors.AsNoTracking().SingleAsync(c => c.TransporterId == TransporterId);

    [Test]
    public async Task NewCursor_RecordsWhenItsFixWasProcessed()
    {
        var before = DateTimeOffset.UtcNow;

        await AdvanceAsync(LastFix);

        var cursor = await CursorAsync();
        Assert.Multiple(() =>
        {
            Assert.That(cursor.LastFixAt, Is.EqualTo(LastFix));
            Assert.That(cursor.LastFixProcessedAt, Is.InRange(before, DateTimeOffset.UtcNow));
        });
    }

    [Test]
    public async Task NewerFix_MovesTheProcessedTime()
    {
        _context.TransporterDetectionCursors.Add(new TransporterDetectionCursor(TransporterId, AccountId, LastFix, LastFix));
        await _context.SaveChangesAsync();
        var before = DateTimeOffset.UtcNow;

        await AdvanceAsync(LastFix.AddMinutes(1));

        var cursor = await CursorAsync();
        Assert.Multiple(() =>
        {
            Assert.That(cursor.LastFixAt, Is.EqualTo(LastFix.AddMinutes(1)));
            Assert.That(cursor.LastFixProcessedAt, Is.InRange(before, DateTimeOffset.UtcNow));
        });
    }

    [Test]
    public async Task OlderFix_LeavesTheCursorAlone()
    {
        _context.TransporterDetectionCursors.Add(new TransporterDetectionCursor(TransporterId, AccountId, LastFix, LastFix));
        await _context.SaveChangesAsync();

        await AdvanceAsync(LastFix.AddMinutes(-1));

        var cursor = await CursorAsync();
        Assert.Multiple(() =>
        {
            Assert.That(cursor.LastFixAt, Is.EqualTo(LastFix));
            Assert.That(cursor.LastFixProcessedAt, Is.EqualTo(LastFix));
        });
    }
}

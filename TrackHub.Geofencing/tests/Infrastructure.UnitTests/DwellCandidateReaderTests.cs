using Common.Domain.Constants;
using Common.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using TrackHub.Geofencing.Infrastructure.Entities;
using TrackHub.Geofencing.Infrastructure.Readers;

namespace TrackHub.Geofencing.Infrastructure.UnitTests;

public class DwellCandidateReaderTests
{
    private static readonly DateTimeOffset Entered = new(2026, 11, 20, 5, 0, 0, TimeSpan.Zero);
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid TrackedTransporter = Guid.NewGuid();

    private ApplicationDbContext _context = null!;
    private Guid _withThreshold;
    private Guid _withoutThreshold;

    [SetUp]
    public async Task SetUp()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.Accounts.Add(new Account { AccountId = AccountId, Status = (short)AccountStatus.Active });
        _context.AccountFeatures.Add(new AccountFeature
        {
            AccountFeatureId = Guid.NewGuid(), AccountId = AccountId, FeatureKey = FeatureKeys.Geofencing, Enabled = true
        });
        _withThreshold = AddGeofence(dwellThresholdMinutes: 60);
        _withoutThreshold = AddGeofence(dwellThresholdMinutes: null);
        _context.TransporterDetectionCursors.Add(new TransporterDetectionCursor(TrackedTransporter, AccountId, Entered, Entered));
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private Guid AddGeofence(int? dwellThresholdMinutes)
    {
        var square = new Polygon(new LinearRing([new(0, 0), new(0, 1), new(1, 1), new(1, 0), new(0, 0)]));
        var geofence = new Geofence(Guid.NewGuid(), square, AccountId, "Zone", null, 1, 1, true)
        {
            DwellThresholdMinutes = dwellThresholdMinutes
        };
        _context.Geofences.Add(geofence);
        return geofence.GeofenceId;
    }

    private Guid AddVisit(Guid geofenceId, DateTimeOffset? departure = null, DateTimeOffset? outsideSince = null,
        DateTimeOffset? settledAt = null, Guid? transporterId = null)
    {
        var visit = new GeofenceEvent(transporterId ?? TrackedTransporter, geofenceId, AccountId, Entered, 0.5, 0.5)
        {
            DepartureTimestamp = departure,
            OutsideSinceAt = outsideSince,
            DwellAlertedAt = settledAt
        };
        _context.GeofenceEvents.Add(visit);
        return visit.GeofenceEventId;
    }

    private async Task<IReadOnlyCollection<Guid>> CandidatesAsync()
    {
        await _context.SaveChangesAsync();
        var candidates = await new GeofenceEventReader(_context).GetDwellAlertCandidatesAsync(CancellationToken.None);
        return [.. candidates.Select(c => c.GeofenceEventId)];
    }

    [Test]
    public async Task OpenVisitOnAGeofenceWithAThreshold_IsACandidate()
    {
        var visit = AddVisit(_withThreshold);

        Assert.That(await CandidatesAsync(), Is.EquivalentTo(new[] { visit }));
    }

    [Test]
    public async Task OpenVisitOnAGeofenceWithoutAThreshold_IsNotACandidate()
    {
        AddVisit(_withoutThreshold);

        Assert.That(await CandidatesAsync(), Is.Empty);
    }

    [Test]
    public async Task ClosedVisit_IsACandidateWithOrWithoutAThreshold()
    {
        var withThreshold = AddVisit(_withThreshold, departure: Entered.AddMinutes(10));
        var withoutThreshold = AddVisit(_withoutThreshold, departure: Entered.AddMinutes(10));

        Assert.That(await CandidatesAsync(), Is.EquivalentTo(new[] { withThreshold, withoutThreshold }));
    }

    [Test]
    public async Task OpenVisitSeenOutsideBeforeItsCrossing_IsNotACandidate()
    {
        AddVisit(_withThreshold, outsideSince: Entered.AddMinutes(59));

        Assert.That(await CandidatesAsync(), Is.Empty);
    }

    [Test]
    public async Task OpenVisitSeenOutsideAtOrAfterItsCrossing_IsACandidate()
    {
        var visit = AddVisit(_withThreshold, outsideSince: Entered.AddMinutes(60));

        Assert.That(await CandidatesAsync(), Is.EquivalentTo(new[] { visit }));
    }

    [Test]
    public async Task SettledVisit_IsNotACandidate()
    {
        AddVisit(_withThreshold, departure: Entered.AddHours(5), settledAt: Entered.AddHours(5));

        Assert.That(await CandidatesAsync(), Is.Empty);
    }

    [Test]
    public async Task VisitOfATransporterWithoutADetectionCursor_IsNotACandidate()
    {
        AddVisit(_withThreshold, transporterId: Guid.NewGuid());

        Assert.That(await CandidatesAsync(), Is.Empty);
    }
}

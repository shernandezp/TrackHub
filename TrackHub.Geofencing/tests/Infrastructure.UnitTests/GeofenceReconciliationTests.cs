// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using Common.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using NetTopologySuite.Geometries;
using TrackHub.Geofencing.Domain.Models;
using TrackHub.Geofencing.Domain.Records;
using TrackHub.Geofencing.Infrastructure;
using TrackHub.Geofencing.Infrastructure.Entities;
using TrackHub.Geofencing.Infrastructure.Writers;

namespace TrackHub.Geofencing.Infrastructure.UnitTests;

[TestFixture]
public class GeofenceReconciliationTests
{
    [Test]
    public async Task ClosingAZone_EndsTheVisitAtTheUnitsLastFix_NeverBeforeItsArrival()
    {
        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var (account, lagging, ahead) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var arrival = DateTimeOffset.UtcNow.AddHours(-5);
        var geofence = new Geofence(Guid.NewGuid(), new Polygon(new LinearRing([new(0, 0), new(0, 1), new(1, 1), new(1, 0), new(0, 0)])),
            account, "Zone", null, 1, 1, true);
        context.Geofences.Add(geofence);
        context.GeofenceEvents.AddRange(
            new GeofenceEvent(lagging, geofence.GeofenceId, account, arrival, 0.5, 0.5),
            new GeofenceEvent(ahead, geofence.GeofenceId, account, arrival, 0.5, 0.5));
        context.TransporterDetectionCursors.AddRange(
            new TransporterDetectionCursor(lagging, account, arrival.AddHours(2), DateTimeOffset.UtcNow),
            new TransporterDetectionCursor(ahead, account, arrival.AddMinutes(-1), DateTimeOffset.UtcNow));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await new GeofenceWriter(context, Mock.Of<IUser>()).UpdateGeofenceAsync(
            new GeofenceDto { GeofenceId = geofence.GeofenceId, Name = "Zone", Type = 1, Color = 1, Active = false, CircleCenter = new CoordinateVm { Latitude = 0.5, Longitude = 0.5 }, CircleRadiusMeters = 100 }, CancellationToken.None);

        var ended = await context.GeofenceEvents.AsNoTracking().ToDictionaryAsync(e => e.TransporterId, e => e.DepartureTimestamp);
        Assert.Multiple(() =>
        {
            Assert.That(ended[lagging], Is.EqualTo(arrival.AddHours(2)));
            Assert.That(ended[ahead], Is.EqualTo(arrival));
        });
    }
}

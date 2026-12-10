using Common.Infrastructure;
using Common.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using TrackHub.TripManagement.Infrastructure.TripDB;
using TrackHub.TripManagement.Infrastructure.TripDB.Configurations;
using TrackHub.TripManagement.Infrastructure.TripDB.Entities;

namespace Infrastructure.UnitTests;

[TestFixture]
public class TollTariffOverlapConstraintTests
{
    private static readonly DateOnly January = new(2026, 1, 1);
    private ThrowawayDatabase _database = null!;
    private Guid _stationId;

    [SetUp]
    public async Task SetUp()
    {
        _database = await ThrowawayDatabase.CreateAsync("trip_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);
        await CreateViewSourcesAsync();
        await MigrateToAsync(null);
        await SeedAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Test]
    public async Task The_database_rejects_a_second_window_covering_the_same_day()
    {
        await AddAsync(January, January.AddMonths(6));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(January.AddMonths(3), null));

        Assert.That(UniqueViolation.Matches(exception!, TollTariffConfiguration.NoOverlapConstraint), Is.True);
    }

    [Test]
    public async Task A_price_change_closes_the_open_row_and_inserts_the_next_in_one_save()
    {
        await AddAsync(January, null);

        await using var context = NewContext();
        var open = await context.TollTariffs.AsTracking().SingleAsync();
        open.EffectiveTo = January.AddMonths(2).AddDays(-1);
        context.TollTariffs.Add(Tariff(January.AddMonths(2), null));
        await context.SaveChangesAsync();

        Assert.That(await NewContext().TollTariffs.CountAsync(), Is.EqualTo(2));
    }

    [Test]
    public async Task The_migration_resolves_overlaps_written_before_the_key_existed()
    {
        await MigrateToAsync("20261108230428_ActiveGroupVisibility");
        await AddAsync(January, null);
        await AddAsync(January.AddMonths(3), January.AddMonths(11));
        await AddAsync(January.AddMonths(3), January.AddMonths(4));

        await MigrateToAsync(null);

        var windows = await NewContext().TollTariffs
            .OrderBy(t => t.EffectiveFrom)
            .Select(t => new { t.EffectiveFrom, t.EffectiveTo })
            .ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(windows, Has.Count.EqualTo(2));
            Assert.That(windows[0].EffectiveTo, Is.EqualTo(January.AddMonths(3).AddDays(-1)));
            Assert.That(windows[1].EffectiveFrom, Is.EqualTo(January.AddMonths(3)));
        });
    }

    // The module's views read Manager's tables, which its own migrations do not create.
    private async Task CreateViewSourcesAsync()
    {
        await using var context = NewContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE SCHEMA app;
            CREATE TABLE app.users (id uuid, username text, accountid uuid, active boolean);
            CREATE TABLE app.transporters (id uuid, accountid uuid);
            CREATE TABLE app.groups (id bigint, active boolean);
            CREATE TABLE app.transporter_group (transporterid uuid, groupid bigint);
            CREATE TABLE app.user_group (userid uuid, groupid bigint);
            """);
    }

    private async Task SeedAsync()
    {
        await using var context = NewContext();
        var station = new TollStation { Name = "Peaje Norte", Point = new Point(-74.08, 4.6) { SRID = 4326 } };
        context.TollStations.Add(station);
        context.TollVehicleClasses.Add(new TollVehicleClass { Code = "I", Name = "Clase I" });
        await context.SaveChangesAsync();
        _stationId = station.TollStationId;
    }

    private async Task AddAsync(DateOnly from, DateOnly? to)
    {
        await using var context = NewContext();
        context.TollTariffs.Add(Tariff(from, to));
        await context.SaveChangesAsync();
    }

    private TollTariff Tariff(DateOnly from, DateOnly? to) => new()
    {
        TollStationId = _stationId,
        TollVehicleClassCode = "I",
        Amount = 10_000m,
        Currency = "COP",
        EffectiveFrom = from,
        EffectiveTo = to,
    };

    private async Task MigrateToAsync(string? migration)
    {
        await using var context = NewContext();
        await context.GetService<IMigrator>().MigrateAsync(migration);
    }

    private ApplicationDbContext NewContext()
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_database.ConnectionString, o => o.UseNetTopologySuite())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options);
}

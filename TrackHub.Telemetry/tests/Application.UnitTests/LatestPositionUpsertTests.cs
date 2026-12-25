using Common.Application.Interfaces;
using Common.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TrackHub.Telemetry.Domain.Models;
using TrackHub.Telemetry.Domain.Records;
using TrackHub.Telemetry.Infrastructure.TelemetryDB;
using TrackHub.Telemetry.Infrastructure.TelemetryDB.Entities;
using TrackHub.Telemetry.Infrastructure.TelemetryDB.Writers;

namespace TrackHub.Telemetry.Application.UnitTests;

[TestFixture]
public class LatestPositionUpsertTests
{
    private ThrowawayDatabase _database = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        _database = await ThrowawayDatabase.CreateAsync("telemetry_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = _database.ConnectionString })
            .Build();
        _services = new ServiceCollection().AddApplicationDbContext(configuration).BuildServiceProvider();

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Test]
    public async Task A_new_transporter_gets_its_row_with_a_time_ordered_id_and_its_attributes()
    {
        var transporterId = await SeedTransporterAsync(Guid.NewGuid());
        var fixAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(-5));

        await WriteAsync(ServicePrincipal(), Position(transporterId, 10, fixAt, new AttributesDto(true, 9, 1500.5, 12.25, null, "raw")));

        var row = await ReadAsync(transporterId);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.TransporterPositionId.Version, Is.EqualTo(7));
            Assert.That(row.Latitude, Is.EqualTo(10));
            Assert.That(row.DeviceDateTime, Is.EqualTo(fixAt));
            Assert.That(row.Attributes, Is.EqualTo(new AttributesVm(true, 9, 1500.5, 12.25, null, "raw")));
        }
    }

    [Test]
    public async Task An_older_fix_never_overwrites_a_newer_one_and_a_newer_fix_always_does()
    {
        var transporterId = await SeedTransporterAsync(Guid.NewGuid());
        var existingAt = DateTimeOffset.UtcNow;
        await WriteAsync(ServicePrincipal(), Position(transporterId, 1, existingAt));

        await WriteAsync(ServicePrincipal(), Position(transporterId, 99, existingAt.AddHours(-1)));
        Assert.That((await ReadAsync(transporterId)).Latitude, Is.EqualTo(1));

        await WriteAsync(ServicePrincipal(), Position(transporterId, 77, existingAt.AddHours(1)));
        Assert.That((await ReadAsync(transporterId)).Latitude, Is.EqualTo(77));
    }

    [TestCase(0, 10, "Main St")]
    [TestCase(1, 10, null)]
    [TestCase(0, 11, null)]
    public async Task A_repeated_fix_keeps_the_address_resolved_for_it(int minutesLater, double latitude, string? expected)
    {
        var transporterId = await SeedTransporterAsync(Guid.NewGuid());
        var fixAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        await WriteAsync(ServicePrincipal(), Position(transporterId, 10, fixAt) with { Address = "Main St" });

        await WriteAsync(ServicePrincipal(), Position(transporterId, latitude, fixAt.AddMinutes(minutesLater)));

        Assert.That((await ReadAsync(transporterId)).Address, Is.EqualTo(expected));
    }

    [Test]
    public async Task One_batch_inserts_new_transporters_and_updates_known_ones()
    {
        var known = await SeedTransporterAsync(Guid.NewGuid());
        var unknown = await SeedTransporterAsync(Guid.NewGuid());
        var now = DateTimeOffset.UtcNow;
        await WriteAsync(ServicePrincipal(), Position(known, 1, now.AddMinutes(-1)));

        await WriteAsync(ServicePrincipal(), Position(known, 2, now), Position(unknown, 3, now));

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReadAsync(known)).Latitude, Is.EqualTo(2));
            Assert.That((await ReadAsync(unknown)).Latitude, Is.EqualTo(3));
        }
    }

    [Test]
    public async Task An_account_bound_principal_writes_its_own_transporter()
    {
        var accountId = Guid.NewGuid();
        var transporterId = await SeedTransporterAsync(accountId);

        await WriteAsync(AccountPrincipal(accountId), Position(transporterId, 10, DateTimeOffset.UtcNow));

        Assert.That((await ReadAsync(transporterId)).Latitude, Is.EqualTo(10));
    }

    private async Task WriteAsync(ICurrentPrincipal principal, params TransporterPositionDto[] positions)
    {
        await using var scope = _services.CreateAsyncScope();
        var writer = new TransporterPositionWriter(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), principal);
        await writer.BulkTransporterPositionAsync(positions, CancellationToken.None);
    }

    private async Task<Infrastructure.TelemetryDB.Entities.TransporterPosition> ReadAsync(Guid transporterId)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .TransporterPositions.SingleAsync(p => p.TransporterId == transporterId);
    }

    private async Task<Guid> SeedTransporterAsync(Guid accountId)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var transporter = new Transporter { TransporterId = Guid.NewGuid(), Name = "t", AccountId = accountId };
        context.Transporters.Add(transporter);
        await context.SaveChangesAsync();
        return transporter.TransporterId;
    }

    private static TransporterPositionDto Position(Guid transporterId, double latitude, DateTimeOffset deviceDateTime, AttributesDto? attributes = null)
        => new(transporterId, null, latitude, 0, null, deviceDateTime, 0, null, null, null, null, null, null, attributes);

    private static ICurrentPrincipal ServicePrincipal()
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.ServiceClient);
        principal.SetupGet(p => p.AccountId).Returns((Guid?)null);
        return principal.Object;
    }

    private static ICurrentPrincipal AccountPrincipal(Guid accountId)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.ServiceClient);
        principal.SetupGet(p => p.AccountId).Returns(accountId);
        return principal.Object;
    }
}

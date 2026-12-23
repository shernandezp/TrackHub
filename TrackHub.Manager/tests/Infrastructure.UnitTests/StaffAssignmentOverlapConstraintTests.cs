using Common.Application.Interfaces;
using Common.Infrastructure;
using Common.Testing;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Moq;
using Npgsql;
using TrackHub.Manager.Domain.Constants;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.Configurations;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;
using TrackHub.Manager.Infrastructure.ManagerDB.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class StaffAssignmentOverlapConstraintTests
{
    private ThrowawayDatabase _database = null!;
    private Guid _accountId;
    private Guid _staffId;
    private Guid _transporterId;

    [SetUp]
    public async Task SetUp()
    {
        _database = await ThrowawayDatabase.CreateAsync("manager_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);

        await using var context = NewContext();
        await context.Database.MigrateAsync();

        var account = new Account("Acme", null, 1, true);
        context.Accounts.Add(account);
        context.TransporterTypes.Add(new TransporterType(1, false, 0, 0, 0, 30, 30));
        await context.SaveChangesAsync();

        await using var seed = NewContext();
        var staff = new StaffMember(account.AccountId, "Ana", null, null, null, true, null, null, null, null);
        var transporter = new Transporter("Truck 1", 1, account.AccountId);
        seed.StaffMembers.Add(staff);
        seed.Transporters.Add(transporter);
        await seed.SaveChangesAsync();

        (_accountId, _staffId, _transporterId) = (account.AccountId, staff.StaffId, transporter.TransporterId);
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
    public async Task The_database_rejects_a_second_assignment_covering_the_same_time()
    {
        var start = DateTimeOffset.UtcNow;
        await AddAsync(start, null, StaffAssignmentStatuses.Active);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(start.AddDays(1), null, StaffAssignmentStatuses.Active));

        Assert.That(UniqueViolation.Matches(exception!, StaffTransporterAssignmentConfiguration.NoOverlapConstraint), Is.True);
    }

    [Test]
    public async Task Contiguous_cancelled_and_zero_length_assignments_do_not_overlap()
    {
        var start = DateTimeOffset.UtcNow;
        await AddAsync(start, start.AddDays(1), StaffAssignmentStatuses.Ended);
        await AddAsync(start.AddDays(1), start.AddDays(1), StaffAssignmentStatuses.Ended);
        await AddAsync(start, null, StaffAssignmentStatuses.Cancelled);

        await AddAsync(start.AddDays(1), null, StaffAssignmentStatuses.Active);
    }

    [Test]
    public async Task The_history_names_who_created_an_assignment()
    {
        var userId = Guid.NewGuid();
        await using var context = NewContext();
        context.Users.Add(new User(userId, "alice", true, _accountId));
        var start = DateTimeOffset.UtcNow;
        string[] creators = [$"User:{userId}", $"Staff:{_staffId}", $"User:{Guid.NewGuid()}"];
        context.StaffTransporterAssignments.AddRange(creators.Select((creator, i) => new StaffTransporterAssignment(
            _accountId, _staffId, _transporterId, start.AddDays(-i), start.AddDays(-i).AddHours(1), StaffAssignmentTypes.Regular, StaffAssignmentStatuses.Ended, creator)));
        await context.SaveChangesAsync();

        var page = await new StaffAssignmentReader(context, Principal()).GetStaffAssignmentHistoryAsync(
            _accountId, null, null, null, null, 0, 50, CancellationToken.None);

        Assert.That(page.Items.Select(a => a.CreatedByName), Is.EqualTo(new[] { "alice", "Ana", null }));
    }

    [Test]
    public async Task An_assignment_that_loses_the_race_is_a_conflict()
    {
        var start = DateTimeOffset.UtcNow;
        await using var rival = new NpgsqlConnection(_database.ConnectionString);
        await rival.OpenAsync();
        await using var transaction = await rival.BeginTransactionAsync();
        await using (var insert = new NpgsqlCommand(
            """
            INSERT INTO app.staff_transporter_assignments
                (id, accountid, staffid, transporterid, startsat, assignmenttype, status, createdbyprincipal, "Created", "LastModified")
            VALUES (uuidv7(), @account, @staff, @transporter, @start, 'Regular', 'Active', 'test', now(), now())
            """, rival, transaction))
        {
            insert.Parameters.AddWithValue("account", _accountId);
            insert.Parameters.AddWithValue("staff", _staffId);
            insert.Parameters.AddWithValue("transporter", _transporterId);
            insert.Parameters.AddWithValue("start", start);
            await insert.ExecuteNonQueryAsync();
        }

        await using var context = NewContext();
        var writer = new StaffAssignmentWriter(context, Principal());
        var assign = writer.AssignStaffToTransporterAsync(_staffId, _transporterId, start, StaffAssignmentTypes.Regular, CancellationToken.None);

        await WaitUntilBlockedOnTheRivalAsync();
        await transaction.CommitAsync();

        await Assert.ThrowsAsync<ConflictException>(() => assign);
    }

    [Test]
    public async Task Moving_an_end_into_the_next_assignment_is_a_conflict()
    {
        var handover = DateTimeOffset.UtcNow.AddDays(7);
        var first = await WithWriterAsync(w => w.AssignStaffToTransporterAsync(
            _staffId, _transporterId, DateTimeOffset.UtcNow.AddHours(-1), StaffAssignmentTypes.Regular, CancellationToken.None));
        await WithWriterAsync(w => w.EndStaffAssignmentAsync(first.StaffTransporterAssignmentId, handover, CancellationToken.None));
        await WithWriterAsync(w => w.AssignStaffToTransporterAsync(
            _staffId, _transporterId, handover, StaffAssignmentTypes.Temporary, CancellationToken.None));

        await Assert.ThrowsAsync<ConflictException>(() => WithWriterAsync(
            w => w.EndStaffAssignmentAsync(first.StaffTransporterAssignmentId, handover.AddDays(3), CancellationToken.None)));
    }

    [Test]
    public async Task The_migration_cancels_overlaps_written_before_the_key_existed()
    {
        await MigrateToAsync("20261116200700_ProtocolTypeRestProviders");
        var start = DateTimeOffset.UtcNow;
        await AddAsync(start, null, StaffAssignmentStatuses.Active);
        await AddAsync(start.AddDays(1), null, StaffAssignmentStatuses.Active);
        await AddAsync(start.AddDays(-10), start.AddDays(-5), StaffAssignmentStatuses.Ended);

        await MigrateToAsync(null);

        await using var context = NewContext();
        var statuses = await context.StaffTransporterAssignments.OrderBy(x => x.StartsAt).Select(x => x.Status).ToListAsync();
        Assert.That(statuses, Is.EqualTo(new[]
        {
            StaffAssignmentStatuses.Ended, StaffAssignmentStatuses.Active, StaffAssignmentStatuses.Cancelled,
        }));
    }

    private async Task MigrateToAsync(string? migration)
    {
        await using var context = NewContext();
        await context.GetService<IMigrator>().MigrateAsync(migration);
    }

    private async Task WithWriterAsync(Func<StaffAssignmentWriter, Task> action)
    {
        await using var context = NewContext();
        await action(new StaffAssignmentWriter(context, Principal()));
    }

    private async Task<T> WithWriterAsync<T>(Func<StaffAssignmentWriter, Task<T>> action)
    {
        await using var context = NewContext();
        return await action(new StaffAssignmentWriter(context, Principal()));
    }

    private async Task AddAsync(DateTimeOffset startsAt, DateTimeOffset? endsAt, string status)
    {
        await using var context = NewContext();
        context.StaffTransporterAssignments.Add(new StaffTransporterAssignment(
            _accountId, _staffId, _transporterId, startsAt, endsAt, StaffAssignmentTypes.Regular, status, "test")
            { Created = DateTimeOffset.UtcNow });
        await context.SaveChangesAsync();
    }

    private async Task WaitUntilBlockedOnTheRivalAsync()
    {
        await using var probe = new NpgsqlConnection(_database.ConnectionString);
        await probe.OpenAsync();
        await using var waiting = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", probe);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while ((long)(await waiting.ExecuteScalarAsync())! == 0)
        {
            Assert.That(DateTimeOffset.UtcNow, Is.LessThan(deadline), "the writer never reached the insert");
            await Task.Delay(50);
        }
    }

    private ApplicationDbContext NewContext()
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_database.ConnectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options);

    private ICurrentPrincipal Principal()
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(x => x.AccountId).Returns(_accountId);
        principal.SetupGet(x => x.PrincipalType).Returns(PrincipalType.User);
        principal.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        return principal.Object;
    }
}

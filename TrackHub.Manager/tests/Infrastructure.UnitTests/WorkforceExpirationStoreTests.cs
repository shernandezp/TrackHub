// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using TrackHub.Manager.Domain.Constants;
using TrackHub.Manager.Domain.Interfaces;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.ManagerDB.Jobs;

namespace Infrastructure.UnitTests;

[TestFixture]
public class WorkforceExpirationStoreTests
{
    private static readonly DateOnly Horizon = new(2026, 12, 31);

    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    private static StaffQualification Qualification(Guid accountId, DateOnly? expiresAt, string status = StaffQualificationStatuses.Valid, string type = StaffQualificationTypes.License)
        => new(accountId, Guid.NewGuid(), type, null, null, null, expiresAt, null, status, null, null);

    [Test]
    public async Task GetExpiring_ReturnsOnlyLiveQualificationsOfTheScannedAccountsDueByTheHorizon()
    {
        await using var context = NewContext(nameof(GetExpiring_ReturnsOnlyLiveQualificationsOfTheScannedAccountsDueByTheHorizon));
        var account = Guid.NewGuid();
        var dueBefore = Qualification(account, Horizon.AddDays(-10));
        var dueOnHorizon = Qualification(account, Horizon, type: StaffQualificationTypes.MedicalExam);
        var alreadyExpired = Qualification(account, Horizon.AddDays(-60), StaffQualificationStatuses.Expired);
        context.StaffQualifications.AddRange(
            dueBefore,
            dueOnHorizon,
            alreadyExpired,
            Qualification(account, Horizon.AddDays(-5), StaffQualificationStatuses.Revoked),
            Qualification(account, null),
            Qualification(account, Horizon.AddDays(1)),
            Qualification(Guid.NewGuid(), Horizon.AddDays(-10)));
        await AddStaffAsync(context, account);

        var expiring = await new WorkforceExpirationStore(context).GetExpiringAsync([account], Horizon, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(expiring.Select(q => q.StaffQualificationId),
                Is.EquivalentTo(new[] { dueBefore.StaffQualificationId, dueOnHorizon.StaffQualificationId, alreadyExpired.StaffQualificationId }));
            Assert.That(expiring.Single(q => q.StaffQualificationId == dueOnHorizon.StaffQualificationId),
                Is.EqualTo(new ExpiringQualificationVm(dueOnHorizon.StaffQualificationId, account, dueOnHorizon.StaffId, StaffQualificationTypes.MedicalExam, Horizon)));
        });
    }

    [Test]
    public async Task GetExpiring_LeavesOutARenewedQualification_AndAStaffWhoLeft()
    {
        await using var context = NewContext(nameof(GetExpiring_LeavesOutARenewedQualification_AndAStaffWhoLeft));
        var account = Guid.NewGuid();
        var old = Qualification(account, Horizon.AddDays(-60));
        var renewed = new StaffQualification(account, old.StaffId, old.QualificationType, old.Category, "2", null, Horizon.AddDays(300), null, old.Status, null, null);
        var ofFormerStaff = Qualification(account, Horizon.AddDays(-5));
        context.StaffQualifications.AddRange(old, renewed, ofFormerStaff);
        await AddStaffAsync(context, account, inactive: ofFormerStaff.StaffId);

        var expiring = await new WorkforceExpirationStore(context).GetExpiringAsync([account], Horizon, CancellationToken.None);

        Assert.That(expiring, Is.Empty);
    }

    private static async Task AddStaffAsync(ApplicationDbContext context, Guid account, Guid? inactive = null)
    {
        foreach (var staffId in context.StaffQualifications.Local.Select(q => q.StaffId).Distinct().ToList())
        {
            var staff = new StaffMember(account, "Ana", null, null, null, staffId != inactive, null, null, null, null);
            context.Entry(staff).Property(s => s.StaffId).CurrentValue = staffId;
            context.StaffMembers.Add(staff);
        }

        await context.SaveChangesAsync();
    }
}

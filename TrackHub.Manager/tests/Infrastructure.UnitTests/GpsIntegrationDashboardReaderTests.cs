using Common.Application.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using TrackHub.Manager.Domain.Enums;
using TrackHub.Manager.Domain.Models;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;

namespace TrackHub.Manager.Infrastructure.Tests;

[TestFixture]
public class GpsIntegrationDashboardReaderTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid OperatorId = Guid.NewGuid();

    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    private static OperatorSyncRun Run(OperatorSyncResult result, DateTimeOffset startedAt, int seconds, int attempts = 1)
        => new(AccountId, OperatorId, (int)SyncTriggerType.Automatic, (int)result, startedAt)
        {
            CompletedAt = startedAt.AddSeconds(seconds),
            Attempts = attempts
        };

    private static async Task<GpsIntegrationDashboardVm> DashboardAsync(string name, params OperatorSyncRun[] runs)
    {
        await using var context = NewContext(name);
        await context.OperatorSyncRuns.AddRangeAsync(runs);
        await context.SaveChangesAsync(CancellationToken.None);
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.AccountId).Returns(AccountId);
        using var cache = new MemoryCache(new MemoryCacheOptions());

        return await new GpsIntegrationDashboardReader(context, principal.Object, cache).GetAsync(AccountId, CancellationToken.None);
    }

    [Test]
    public async Task OneSummaryOfTwelveRuns_GivesTheSameFiguresAsTwelveSingleRuns()
    {
        var now = DateTimeOffset.UtcNow;
        var failure = Run(OperatorSyncResult.Failed, now.AddHours(-3), seconds: 8);

        var folded = await DashboardAsync(nameof(OneSummaryOfTwelveRuns_GivesTheSameFiguresAsTwelveSingleRuns) + "-folded",
            Run(OperatorSyncResult.Succeeded, now.AddHours(-1), seconds: 2, attempts: 12), failure);
        var single = await DashboardAsync(nameof(OneSummaryOfTwelveRuns_GivesTheSameFiguresAsTwelveSingleRuns) + "-single",
            [.. Enumerable.Range(0, 12).Select(i => Run(OperatorSyncResult.Succeeded, now.AddHours(-1).AddMinutes(-5 * i), seconds: 2)),
                Run(OperatorSyncResult.Failed, now.AddHours(-3), seconds: 8)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(folded.SyncRunsSucceededLast24h, Is.EqualTo(12));
            Assert.That(folded.SyncRunsFailedLast24h, Is.EqualTo(1));
            Assert.That(folded.AverageSyncDurationSeconds, Is.EqualTo(32d / 13).Within(0.0001));
            Assert.That(folded.SyncRunsSucceededLast24h, Is.EqualTo(single.SyncRunsSucceededLast24h));
            Assert.That(folded.SyncRunsFailedLast24h, Is.EqualTo(single.SyncRunsFailedLast24h));
            Assert.That(folded.AverageSyncDurationSeconds, Is.EqualTo(single.AverageSyncDurationSeconds).Within(0.0001));
        }
    }
}

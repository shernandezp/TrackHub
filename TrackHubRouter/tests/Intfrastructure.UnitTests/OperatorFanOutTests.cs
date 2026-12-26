// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using Common.Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Application.Sync;
using TrackHub.Router.SyncWorker;

namespace TrackHub.Router.Infrastructure.Tests;

[TestFixture]
public class OperatorFanOutTests
{
    [TestCase(OperatorRunOutcome.Succeeded, 1, 0)]
    [TestCase(OperatorRunOutcome.Failed, 0, 1)]
    [TestCase(OperatorRunOutcome.Skipped, 0, 0)]
    public async Task RunAsync_RecordsBackoffOnlyForARealOutcome(OperatorRunOutcome outcome, int successes, int failures)
    {
        var accountId = Guid.NewGuid();
        var @operator = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.Traccar, accountId, new CredentialTokenVm());
        var accounts = new Mock<IAccountReader>();
        accounts.Setup(x => x.GetAccountsToSyncAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AccountSettingsVm(accountId, 60, false, false, GpsIntegrationEnabled: true)]);
        var operators = new Mock<IOperatorReader>();
        operators.Setup(x => x.GetOperatorsByAccountsAsync(accountId, It.IsAny<CancellationToken>())).ReturnsAsync([@operator]);
        var backoff = new Mock<IOperatorSyncBackoff>();
        var services = new ServiceCollection()
            .AddSingleton(Mock.Of<ISender>())
            .AddSingleton(backoff.Object)
            .BuildServiceProvider();
        var fanOut = new OperatorFanOut(services.GetRequiredService<IServiceScopeFactory>(), accounts.Object, operators.Object,
            new ConfigurationBuilder().Build(), NullLogger<OperatorFanOut>.Instance);

        await fanOut.RunAsync("test", DateTimeOffset.UtcNow, (_, _) => true, (_, _, _) => Task.FromResult(outcome), CancellationToken.None);

        backoff.Verify(x => x.RecordSuccessAsync(@operator, It.IsAny<CancellationToken>()), Times.Exactly(successes));
        backoff.Verify(x => x.RecordFailureAsync(@operator, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Exactly(failures));
    }

    // An unchanged health check is written once an hour, so the cadence follows the last attempt
    [TestCase(null, null, true)]
    [TestCase(50, null, true)]
    [TestCase(2, null, false)]
    [TestCase(null, 2, false)]
    [TestCase(50, 2, false)]
    [TestCase(50, 6, true)]
    public void OperatorHealthJob_IsDueFiveMinutesAfterTheLatestOfTheWrittenCheckAndTheAttempt(int? writtenMinutesAgo, int? attemptMinutesAgo, bool due)
    {
        var now = DateTimeOffset.UtcNow;

        Assert.That(OperatorHealthJob.IsDue(now, MinutesAgo(now, writtenMinutesAgo), MinutesAgo(now, attemptMinutesAgo)), Is.EqualTo(due));
    }

    private static DateTimeOffset? MinutesAgo(DateTimeOffset now, int? minutes) => minutes is { } value ? now.AddMinutes(-value) : null;

    [TestCase(2, 0)]
    [TestCase(6, 1)]
    public async Task HealthLoop_FollowsTheAttemptHeldInMemory_WhenTheWrittenCheckIsOld(int attemptMinutesAgo, int dispatches)
    {
        var now = DateTimeOffset.UtcNow;
        var accountId = Guid.NewGuid();
        var @operator = new OperatorVm(Guid.NewGuid(), (int)ProtocolType.Traccar, accountId, new CredentialTokenVm(),
            HealthStatus: "HEALTHY", LastHealthCheckAt: now.AddMinutes(-50));
        var accounts = new Mock<IAccountReader>();
        accounts.Setup(x => x.GetAccountsToSyncAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AccountSettingsVm(accountId, 60, false, false, GpsIntegrationEnabled: true)]);
        var operators = new Mock<IOperatorReader>();
        operators.Setup(x => x.GetOperatorsByAccountsAsync(accountId, It.IsAny<CancellationToken>())).ReturnsAsync([@operator]);
        var services = new ServiceCollection()
            .AddSingleton(Mock.Of<ISender>())
            .AddSingleton(Mock.Of<IOperatorSyncBackoff>())
            .BuildServiceProvider();
        var fanOut = new OperatorFanOut(services.GetRequiredService<IServiceScopeFactory>(), accounts.Object, operators.Object,
            new ConfigurationBuilder().Build(), NullLogger<OperatorFanOut>.Instance);
        var ledger = new SyncRecordLedger();
        var recorder = new FoldingSyncTelemetryRecorder(ledger, TimeProvider.System,
            new DirectSyncTelemetryRecorder(Mock.Of<IOperatorSyncRunWriter>(), Mock.Of<IOperatorHealthCheckSystemWriter>(), Mock.Of<IAlertEventWriter>()),
            NullLogger<FoldingSyncTelemetryRecorder>.Instance);
        await recorder.RecordHealthCheckAsync(
            new OperatorHealthCheckDto(accountId, @operator.OperatorId, "PING", "HEALTHY", 10, now.AddMinutes(-attemptMinutesAgo), now, null, null, 0, null),
            "AUTOMATIC", "HEALTHY", CancellationToken.None);
        var dispatched = 0;

        await fanOut.RunAsync(
            "operator-health",
            now,
            (op, at) => OperatorHealthJob.IsDue(at, op.LastHealthCheckAt, ledger.LastHealthAttemptAt(op.OperatorId)),
            (_, _, _) =>
            {
                dispatched++;
                return Task.FromResult(OperatorRunOutcome.Succeeded);
            },
            CancellationToken.None);

        Assert.That(dispatched, Is.EqualTo(dispatches));
    }
}

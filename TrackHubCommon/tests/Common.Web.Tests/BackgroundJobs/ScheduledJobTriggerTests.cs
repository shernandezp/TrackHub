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

using Common.Application.BackgroundJobs;
using Common.Web.BackgroundJobs;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Common.Web.Tests.BackgroundJobs;

public class ScheduledJobTriggerTests
{
    private sealed class Runs
    {
        private readonly SemaphoreSlim _ran = new(0);
        public void Record() => _ran.Release();
        public Task<bool> NextAsync(TimeSpan within) => _ran.WaitAsync(within);
    }

    private sealed class HourlyJob(Runs runs) : IScheduledJob
    {
        public static TimeSpan Interval => TimeSpan.FromHours(1);
        public static TimeSpan StartupDelay => TimeSpan.Zero;

        public Task RunOnceAsync(DateTimeOffset now, CancellationToken cancellationToken)
        {
            runs.Record();
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task ARequestedRunStartsTheNextCycleWithoutWaitingTheInterval()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<Runs>();
        services.AddScheduledJob<HourlyJob>();
        await using var provider = services.BuildServiceProvider();
        var runs = provider.GetRequiredService<Runs>();
        var host = provider.GetServices<IHostedService>().Single();

        await host.StartAsync(CancellationToken.None);
        (await runs.NextAsync(TimeSpan.FromSeconds(10))).Should().BeTrue("the first cycle runs after the startup delay");
        (await runs.NextAsync(TimeSpan.FromMilliseconds(300))).Should().BeFalse("the next cycle is an hour away");

        var trigger = provider.GetRequiredService<ScheduledJobTrigger<HourlyJob>>();
        for (var request = 0; request < 5; request++)
        {
            trigger.RunSoon();
        }

        (await runs.NextAsync(TimeSpan.FromSeconds(10))).Should().BeTrue("a requested run does not wait for the interval");
        await runs.NextAsync(TimeSpan.FromMilliseconds(300));
        (await runs.NextAsync(TimeSpan.FromMilliseconds(300))).Should().BeFalse("a burst of requests is at most one run plus one queued behind it");
        await host.StopAsync(CancellationToken.None);
    }
}

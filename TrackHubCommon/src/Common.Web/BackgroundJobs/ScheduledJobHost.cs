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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Common.Web.BackgroundJobs;

/// <summary>
/// Drives one <see cref="IScheduledJob"/>: startup delay, a scope per cycle, and exponential backoff after
/// consecutive failures so a broken dependency does not produce an error every cycle around the clock.
/// </summary>
public sealed class ScheduledJobHost<TJob>(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledJobHost<TJob>> logger,
    ScheduledJobSchedule<TJob>? schedule = null,
    ScheduledJobTrigger<TJob>? trigger = null) : BackgroundService
    where TJob : class, IScheduledJob
{
    private static readonly TimeSpan MaxFailureBackoff = TimeSpan.FromMinutes(15);
    private const int FailuresLoggedAtError = 3;
    private static readonly string JobName = typeof(TJob).Name;

    private TimeSpan Interval => schedule?.Interval ?? TJob.Interval;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!await DelayAsync(TJob.StartupDelay, stoppingToken))
        {
            return;
        }

        var consecutiveFailures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<TJob>()
                    .RunOnceAsync(DateTimeOffset.UtcNow, stoppingToken);

                if (consecutiveFailures > 0)
                {
                    logger.LogInformation("{Job} recovered after {Failures} failed cycle(s).", JobName, consecutiveFailures);
                }
                consecutiveFailures = 0;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                // The first failures are an incident; a persistent one is an environment problem, and
                // logging it at Error every cycle floods the log store without adding information.
                if (consecutiveFailures <= FailuresLoggedAtError)
                {
                    logger.LogError(ex, "{Job} cycle failed ({Failures} consecutive).", JobName, consecutiveFailures);
                }
                else
                {
                    logger.LogWarning("{Job} cycle failed ({Failures} consecutive): {Error}", JobName, consecutiveFailures, ex.Message);
                }
            }

            // A requested run cuts the wait short only while the job is healthy: it must not defeat the backoff.
            if (!await DelayAsync(NextDelay(consecutiveFailures, Interval), stoppingToken, consecutiveFailures == 0 ? trigger : null))
            {
                break;
            }
        }

        if (schedule?.RunOnStop == true)
        {
            await RunFinalCycleAsync();
        }
    }

    // Bounded by the host's shutdown timeout; the stopping token has already fired.
    private async Task RunFinalCycleAsync()
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<TJob>().RunOnceAsync(DateTimeOffset.UtcNow, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Job} final cycle at shutdown failed.", JobName);
        }
    }

    /// <summary>
    /// Doubles the interval per consecutive failure, capped at 15 minutes OR the job's own interval,
    /// whichever is longer: a daily job that fails must wait until tomorrow, not retry every quarter hour.
    /// </summary>
    internal static TimeSpan NextDelay(int consecutiveFailures, TimeSpan interval)
    {
        if (consecutiveFailures == 0)
        {
            return interval;
        }

        var cap = interval > MaxFailureBackoff ? interval : MaxFailureBackoff;
        var backoff = TimeSpan.FromSeconds(interval.TotalSeconds * Math.Pow(2, Math.Min(consecutiveFailures, 5)));
        return backoff < cap ? backoff : cap;
    }

    private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken stoppingToken, ScheduledJobTrigger<TJob>? trigger = null)
    {
        try
        {
            if (trigger is null)
            {
                await Task.Delay(delay, stoppingToken);
                return true;
            }

            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            await Task.WhenAny(Task.Delay(delay, waiting.Token), trigger.WaitAsync(waiting.Token));
            await waiting.CancelAsync();
            stoppingToken.ThrowIfCancellationRequested();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}

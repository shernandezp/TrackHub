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

using Common.Testing;
using Microsoft.EntityFrameworkCore;
using TrackHub.Security.Domain.Interfaces;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Entities;
using TrackHub.Security.Infrastructure.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class AtomicSaveTests
{
    [Test]
    public async Task AChangeWhoseMessageFails_IsNotSaved_AndTheDispatcherIsCalledAfterTheCommit()
    {
        await using var database = await ThrowawayDatabase.CreateAsync("security_atomic");
        if (database is null)
        {
            Assert.Ignore(ThrowawayDatabase.Unavailable);
        }

        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(database!.ConnectionString).Options);
        await context.Database.EnsureCreatedAsync();
        var signal = new Mock<IOutboxSignal>();
        var visible = new List<int>();
        signal.Setup(s => s.MessageEnqueued()).Callback(() => visible.Add(CountOutside(database.ConnectionString)));
        var save = new AtomicSave(context, signal.Object);
        var outbox = new OutboxWriter(context, signal.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => save.RunAsync<bool>(async () =>
        {
            await outbox.EnqueueAsync("Test", "{}", null, CancellationToken.None);
            throw new InvalidOperationException();
        }, CancellationToken.None));
        Assert.That(await context.OutboxMessages.CountAsync(), Is.Zero);

        visible.Clear();
        await save.RunAsync(async () =>
        {
            await outbox.EnqueueAsync("Test", "{}", null, CancellationToken.None);
            return true;
        }, CancellationToken.None);

        Assert.That(visible, Is.EqualTo(new[] { 0, 1 }), "only the second call finds the message");
    }

    private static int CountOutside(string connectionString)
    {
        using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options);
        return context.OutboxMessages.Count();
    }
}

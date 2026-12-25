// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using Microsoft.EntityFrameworkCore;

namespace Common.Infrastructure;

public static class ConcurrentSave
{
    /// <summary>Repeats a change on the row's current values when another request saved it first. Needs a concurrency token.</summary>
    public static async Task OnLatestAsync(Func<Task> changeAndSave, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await changeAndSave();
                return;
            }
            catch (DbUpdateConcurrencyException exception)
            {
                foreach (var entry in exception.Entries)
                {
                    await entry.ReloadAsync(cancellationToken);
                }
            }
        }
    }
}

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

namespace TrackHub.Security.Domain.Interfaces;

public interface IOutboxWriter
{
    /// <param name="orderingKey">The entity the message is about; messages sharing a key are dispatched in write order.</param>
    Task EnqueueAsync(string messageType, string payloadJson, string? orderingKey, CancellationToken cancellationToken);

    /// <summary>
    /// Atomically moves ONE pending message to Dispatching. False when another instance got there
    /// first, so two Security replicas never send Manager the same message.
    /// </summary>
    Task<bool> TryClaimAsync(Guid outboxMessageId, string owner, CancellationToken cancellationToken);

    /// <summary>Returns claims older than <paramref name="staleBefore"/> to Pending.</summary>
    Task<int> ReclaimStaleAsync(DateTimeOffset staleBefore, CancellationToken cancellationToken);

    Task MarkCompletedAsync(Guid outboxMessageId, CancellationToken cancellationToken);

    /// <summary>Records the failure and schedules the retry, or gives up at <c>MaxAttempts</c>.</summary>
    Task MarkAttemptFailedAsync(Guid outboxMessageId, string error, CancellationToken cancellationToken);

    /// <summary>Drops completed and discarded messages older than <paramref name="before"/>; the table is a queue, not a log.</summary>
    Task<int> PurgeCompletedAsync(DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>
    /// Returns exhausted messages (one, or all when null) to Pending with a fresh attempt budget; one a
    /// later completed message about the same entity has superseded is discarded instead.
    /// </summary>
    Task<int> ReplayFailedAsync(Guid? outboxMessageId, CancellationToken cancellationToken);

    Task<int> DiscardFailedAsync(Guid? outboxMessageId, CancellationToken cancellationToken);
}

public interface IOutboxReader
{
    /// <summary>Due messages, at most the oldest pending one per ordering key.</summary>
    Task<IReadOnlyCollection<OutboxMessageVm>> GetDispatchableAsync(int take, CancellationToken cancellationToken);

    Task<int> CountFailedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyCollection<FailedOutboxMessageVm>> GetFailedAsync(int take, CancellationToken cancellationToken);
}

/// <summary>Tells the dispatcher a message is waiting, so Manager hears of a change now rather than at the next cycle.</summary>
public interface IOutboxSignal
{
    void MessageEnqueued();
}

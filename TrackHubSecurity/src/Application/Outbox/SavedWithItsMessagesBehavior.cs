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

using TrackHub.Security.Domain.Interfaces;

namespace TrackHub.Security.Application.Outbox;

public sealed class SavedWithItsMessagesBehavior<TRequest, TResponse>(IAtomicSave atomicSave)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private static readonly bool Applies = typeof(TRequest).IsDefined(typeof(SavedWithItsMessagesAttribute), inherit: false);

    public Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
        => Applies ? atomicSave.RunAsync(next, cancellationToken) : next();
}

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

// The caller has no token yet, so this runs outside the mediator pipeline, from its REST endpoint.
public interface ILoginPasswordService
{
    /// <summary>False for every refusal, so the endpoint answers them all alike.</summary>
    Task<bool> ReplaceTemporaryPasswordAsync(string emailAddress, string currentPassword, string newPassword, CancellationToken cancellationToken);
}

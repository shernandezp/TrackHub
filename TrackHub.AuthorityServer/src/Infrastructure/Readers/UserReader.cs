// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using TrackHub.AuthorityServer.Domain.Interfaces;

namespace TrackHub.AuthorityServer.Infrastructure.Readers;
public sealed class UserReader(SecurityDbContext context) : IUserReader
{
    public async Task<string?> GetUserRoleAsync(Guid userId, CancellationToken cancellationToken)
        => (await UserRoleRanks.OfAsync(context, [userId], cancellationToken)).TryGetValue(userId, out var role) ? role.Name : null;
}

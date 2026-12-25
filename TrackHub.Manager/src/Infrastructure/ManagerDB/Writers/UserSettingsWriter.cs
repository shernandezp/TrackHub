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

using Common.Application.Exceptions;
using Common.Application.Interfaces;
using TrackHub.Manager.Infrastructure.Entities;
using TrackHub.Manager.Infrastructure.Interfaces;

namespace TrackHub.Manager.Infrastructure.ManagerDB.Writers;

// UpdateUserSettingsAsync is the [Authorize(Profile/Edit)] SELF surface: the row key is a UserId off the wire, so the
// caller is bound to their own row here (the enforcement point UpdateUserSettingsCommand's
// [AccountScopeEnforcedInHandler] marker cites). The rows are created and removed by UserWriter with their user.
public sealed class UserSettingsWriter(IApplicationDbContext context, ICurrentPrincipal principal) : IUserSettingsWriter
{
    private void RequireSelf(Guid userId)
    {
        if ((principal.PrincipalType == PrincipalType.ServiceClient && !principal.AccountId.HasValue)
            || principal.UserId == userId)
        {
            return;
        }

        throw new ForbiddenAccessException("Insufficient permissions. Settings may only be changed for the calling user.");
    }

    public async Task UpdateUserSettingsAsync(UserSettingsDto userSettingsDto, CancellationToken cancellationToken)
    {
        RequireSelf(userSettingsDto.UserId);

        var userSettings = await context.UserSettings.FindAsync([userSettingsDto.UserId], cancellationToken)
            ?? throw new NotFoundException(nameof(UserSettings), $"{userSettingsDto.UserId}");

        context.UserSettings.Attach(userSettings);

        userSettings.Language = userSettingsDto.Language;
        userSettings.Style = userSettingsDto.Style;
        userSettings.Navbar = userSettingsDto.Navbar;

        await context.SaveChangesAsync(cancellationToken);
    }
}

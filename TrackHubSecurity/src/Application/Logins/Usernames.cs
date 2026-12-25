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

namespace TrackHub.Security.Application.Logins;

public static class Usernames
{
    private const int SuffixRoom = 10;

    public static string FromEmailAddress(string emailAddress)
    {
        var localPart = emailAddress.Trim().Split('@')[0].ToLowerInvariant();
        var room = ColumnMetadata.DefaultUserNameLength - SuffixRoom;
        return localPart.Length <= room ? localPart : localPart[..room];
    }

    public static string FirstFree(string wanted, IReadOnlyCollection<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(wanted))
        {
            return wanted;
        }

        var suffix = 2;
        while (used.Contains($"{wanted}{suffix}"))
        {
            suffix++;
        }

        return $"{wanted}{suffix}";
    }
}

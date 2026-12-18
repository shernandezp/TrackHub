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

namespace TrackHub.Router.Domain.Helpers;

public static class CursorPaging
{
    // Each page starts at the last item's time, so the items of that instant come back and are skipped by key; a full
    // page within one instant cannot move on and fails rather than skip the rest of it.
    public static async Task<IReadOnlyList<T>> ReadAsync<T, TKey>(
        DateTimeOffset from,
        Func<DateTimeOffset, Task<(IReadOnlyList<T> Items, bool More)>> readPage,
        Func<T, DateTimeOffset> timeOf,
        Func<T, TKey> keyOf)
        where TKey : notnull
    {
        var items = new List<T>();
        var seen = new HashSet<TKey>();
        var start = from;
        while (true)
        {
            var (page, more) = await readPage(start);
            items.AddRange(page.Where(item => seen.Add(keyOf(item))));
            if (!more || page.Count == 0)
            {
                return items;
            }

            var last = timeOf(page[^1]);
            if (last <= start)
            {
                throw new InvalidOperationException($"The provider returned a full page within {start:O}; the rest of that instant cannot be read.");
            }

            start = last;
        }
    }
}

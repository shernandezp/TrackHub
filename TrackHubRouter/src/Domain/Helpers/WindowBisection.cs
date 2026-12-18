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

public static class WindowBisection
{
    // read answers null when the window holds more than one request returns (a row cap was reached or the range was
    // refused as too large); the window is then halved and each half read again, down to minSpan.
    public static async Task<IReadOnlyList<T>> ReadAsync<T>(
        DateTimeOffset from,
        DateTimeOffset to,
        TimeSpan minSpan,
        Func<DateTimeOffset, DateTimeOffset, Task<IReadOnlyList<T>?>> read)
    {
        if (await read(from, to) is { } rows)
        {
            return rows;
        }

        if (to - from <= minSpan)
        {
            throw new InvalidOperationException($"The provider holds more rows than one request returns between {from:O} and {to:O}.");
        }

        var middle = from + (to - from) / 2;
        return [.. await ReadAsync(from, middle, minSpan, read), .. await ReadAsync(middle, to, minSpan, read)];
    }
}

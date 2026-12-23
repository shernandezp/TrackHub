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

using System.Globalization;

namespace Common.Domain.Helpers;

/// <summary>Record codes of the form <c>PREFIX-PERIOD-0001</c>, numbered within their prefix and period.</summary>
public static class CodeSequence
{
    public static string Head(string prefix, string period) => $"{prefix}-{period}-";

    public static string Format(string head, int number, int digits = 4)
        => head + number.ToString(new string('0', digits), CultureInfo.InvariantCulture);

    /// <summary>One past the highest number already issued under <paramref name="head"/>; codes typed by hand are ignored.</summary>
    public static int NextNumber(IEnumerable<string> existingCodes, string head)
    {
        var highest = 0;
        foreach (var code in existingCodes)
        {
            if (code.StartsWith(head, StringComparison.Ordinal)
                && int.TryParse(code.AsSpan(head.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                && number > highest)
            {
                highest = number;
            }
        }

        return highest + 1;
    }
}

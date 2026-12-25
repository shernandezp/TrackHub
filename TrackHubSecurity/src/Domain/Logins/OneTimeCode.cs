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

using System.Security.Cryptography;
using System.Text;

namespace TrackHub.Security.Domain.Logins;

/// <summary>
/// SHA-256, hex, no salt: the code is short-lived, single-use and attempt-limited, while a
/// deterministic digest makes redemption a single comparison.
/// </summary>
public static class OneTimeCode
{
    public static string Generate(int digits)
        => RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, digits)).ToString($"D{digits}");

    public static string Hash(string code)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    /// <summary>Constant-time: string equality on the digest leaks a timing signal.</summary>
    public static bool Matches(string? storedHash, string candidate)
        => !string.IsNullOrEmpty(storedHash)
            && !string.IsNullOrEmpty(candidate)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(storedHash), Encoding.UTF8.GetBytes(Hash(candidate)));
}

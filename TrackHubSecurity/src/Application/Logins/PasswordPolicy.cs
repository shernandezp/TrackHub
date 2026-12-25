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

namespace TrackHub.Security.Application.Logins;

public static class PasswordPolicy
{
    public const int GeneratedLength = 12;

    private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lowercase = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";

    private static readonly (Func<string, bool> Holds, string Message)[] Rules =
    [
        (p => p.Length >= ColumnMetadata.MinimumPasswordLength, $"Password must be at least {ColumnMetadata.MinimumPasswordLength} characters long."),
        (p => p.Length <= ColumnMetadata.DefaultPasswordLength, $"Password must be at most {ColumnMetadata.DefaultPasswordLength} characters long."),
        (p => p.Any(char.IsAsciiLetterUpper), "Password must contain at least one uppercase letter."),
        (p => p.Any(char.IsAsciiLetterLower), "Password must contain at least one lowercase letter."),
        (p => p.Any(char.IsAsciiDigit), "Password must contain at least one digit.")
    ];

    public static IReadOnlyList<string> Failures(string? password)
        => string.IsNullOrEmpty(password)
            ? ["Password must not be empty."]
            : [.. Rules.Where(rule => !rule.Holds(password)).Select(rule => rule.Message)];

    public const string SameAsTheTemporaryOne = "The new password must differ from the temporary one.";

    public static IReadOnlyList<string> ReplacementFailures(string? temporaryPassword, string? newPassword)
        => [.. Failures(newPassword), .. newPassword == temporaryPassword ? [SameAsTheTemporaryOne] : Array.Empty<string>()];

    public static IRuleBuilderOptionsConditions<T, string> MeetsPasswordPolicy<T>(this IRuleBuilder<T, string> rule)
        => rule.Custom((password, context) =>
        {
            foreach (var failure in Failures(password))
            {
                context.AddFailure(failure);
            }
        });

    // Look-alike characters (0/O, 1/l/I) are left out: the password is read from a message and typed once.
    public static string Generate()
    {
        var characters = new List<char>
        {
            Pick(Uppercase),
            Pick(Lowercase),
            Pick(Digits)
        };
        var all = Uppercase + Lowercase + Digits;
        while (characters.Count < GeneratedLength)
        {
            characters.Add(Pick(all));
        }

        var shuffled = characters.ToArray();
        RandomNumberGenerator.Shuffle<char>(shuffled);
        return new string(shuffled);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}

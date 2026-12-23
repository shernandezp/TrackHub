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

namespace Common.Domain.Regional;

/// <summary>How an account counts money and fuel. Storage stays in litres; the unit is how people read and type volumes.</summary>
public readonly record struct AccountRegion(string CountryCode, string CurrencyCode, string VolumeUnit)
{
    public const string Liters = "Liters";
    public const string Gallons = "Gallons";

    public static AccountRegion Default { get; } = new("CO", "COP", Gallons);

    public static bool IsValid(AccountRegion region)
        => IsLetters(region.CountryCode, 2) && IsLetters(region.CurrencyCode, 3) && region.VolumeUnit is Liters or Gallons;

    public static AccountRegion Normalize(AccountRegion region)
        => new(region.CountryCode.ToUpperInvariant(), region.CurrencyCode.ToUpperInvariant(), region.VolumeUnit);

    private static bool IsLetters(string? value, int length)
        => value is not null && value.Length == length && value.All(char.IsAsciiLetter);
}

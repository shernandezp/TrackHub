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

namespace TrackHub.Reporting.Domain.Helpers;

// How a quantity or an amount is written in every output: grouped thousands, two decimals. Counts and
// identifiers are integers and stay as they are.
public static class ReportNumbers
{
    private static readonly string[] Coordinates = ["Latitude", "Longitude"];

    public static bool IsDecimal(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying == typeof(decimal) || underlying == typeof(double) || underlying == typeof(float);
    }

    public static string Format(string propertyName) => Coordinates.Contains(propertyName) ? "0.00000" : "#,##0.00";
}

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

using Common.Domain.Extensions;

namespace Common.Domain.Logins;

/// <summary>Spends what a real verification costs where there is no hash to check, so a refusal takes as long either way.</summary>
public static class PasswordTiming
{
    private static readonly string Placeholder = "unused-placeholder".HashPassword();

    public static void SpendOn(string password) => Placeholder.VerifyHashedPassword(password);
}

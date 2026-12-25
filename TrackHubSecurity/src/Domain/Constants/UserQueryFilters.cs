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

namespace TrackHub.Security.Domain.Constants;

/// <summary>
/// The columns the administrative user list may be filtered on. <c>Password</c> is deliberately
/// absent: an equality filter over the stored hash is an oracle against it.
/// </summary>
public static class UserQueryFilters
{
    public const string EmailAddress = "EmailAddress";

    public static readonly IReadOnlySet<string> Allowed =
        new HashSet<string>(StringComparer.Ordinal)
        { "UserId", "AccountId", "Username", EmailAddress, "Active", "IntegrationUser" };
}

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

using System.Security.Claims;

namespace TrackHub.AuthorityServer.Web.Helpers;

/// <summary>The claim names and values every sign-in path writes and reads.</summary>
public static class TokenClaims
{
    public const string PrincipalType = "principal_type";
    public const string UserId = "user_id";
    public const string AccountId = "account_id";
    public const string StaffId = "staff_id";
    public const string StaffCredentialId = "staff_credential_id";
    public const string ClientId = "client_id";

    public const string User = nameof(Common.Application.Interfaces.PrincipalType.User);
    public const string Staff = nameof(Common.Application.Interfaces.PrincipalType.Staff);
    public const string ServiceClient = nameof(Common.Application.Interfaces.PrincipalType.ServiceClient);

    public const string ServiceRole = "service";
    public const string StaffMobileClientId = "staff_mobile_client";

    /// <summary>A principal that names no kind is a portal user: the first tokens carried none.</summary>
    public static bool IsOfKind(ClaimsPrincipal principal, string kind)
        => string.Equals(principal.FindFirst(PrincipalType)?.Value ?? User, kind, StringComparison.OrdinalIgnoreCase);
}

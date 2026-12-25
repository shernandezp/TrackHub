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

using TrackHub.Security.Domain.Constants;
using TrackHub.Security.Domain.Logins;

namespace TrackHub.Security.Application.Logins;

public static class AccessCodes
{
    public static (string Code, AccessCodeDto Stored) New(DateTimeOffset now)
    {
        var code = OneTimeCode.Generate(AccessCodePolicy.Digits);
        return (code, new AccessCodeDto(OneTimeCode.Hash(code), now.Add(AccessCodePolicy.Validity)));
    }

    public static async Task<string> ReissueAsync(IMembershipWriter writer, Guid userId, CancellationToken cancellationToken)
    {
        var (code, stored) = New(DateTimeOffset.UtcNow);
        await writer.IssueAccessCodeAsync(userId, stored, cancellationToken);
        return code;
    }

    public static PendingAccessCodeVm? Redeemable(IEnumerable<PendingAccessCodeVm> waiting, string code, DateTimeOffset now)
        => waiting.FirstOrDefault(membership => membership.ExpiresAt > now && OneTimeCode.Matches(membership.CodeHash, code));
}

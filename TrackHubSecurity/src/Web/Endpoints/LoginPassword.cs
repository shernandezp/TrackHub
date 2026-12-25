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

using Common.Domain.Constants;
using TrackHub.Security.Application.Logins;
using TrackHub.Security.Domain.Interfaces;

namespace TrackHub.Security.Web.Endpoints;

// A person holding a temporary password has no token, so this cannot be a GraphQL mutation.
public sealed class LoginPassword : EndpointGroupBase
{
    public const string RateLimitPolicy = "login-password";
    public const int RequestsPerMinute = 10;

    private const string NewPasswordField = "newPassword";
    private const string Refused = "The e-mail or temporary password is not correct.";

    public override void Map(WebApplication app)
        => app.MapPost("~/login/password", Replace)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);

    public sealed record LoginPasswordRequest(string? EmailAddress, string? CurrentPassword, string? NewPassword);

    public static async Task<IResult> Replace(
        LoginPasswordRequest request,
        ILoginPasswordService service,
        ILogger<LoginPassword> logger,
        CancellationToken cancellationToken)
    {
        var failures = PasswordPolicy.ReplacementFailures(request.CurrentPassword, request.NewPassword);
        if (failures.Count > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { [NewPasswordField] = [.. failures] });
        }

        // A malformed request answers like a wrong password, or its shape becomes an oracle.
        if (!NamesACredential(request))
        {
            return Rejected();
        }

        try
        {
            return await service.ReplaceTemporaryPasswordAsync(request.EmailAddress!, request.CurrentPassword!, request.NewPassword!, cancellationToken)
                ? Results.NoContent()
                : Rejected();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Replacing a temporary password failed before reaching an outcome.");
            throw;
        }
    }

    private static bool NamesACredential(LoginPasswordRequest request)
        => !string.IsNullOrWhiteSpace(request.EmailAddress)
            && request.EmailAddress.Length <= ColumnMetadata.DefaultEmailLength
            && !string.IsNullOrEmpty(request.CurrentPassword)
            && request.CurrentPassword.Length <= ColumnMetadata.DefaultPasswordLength;

    private static IResult Rejected()
        => Results.Problem(detail: Refused, statusCode: StatusCodes.Status401Unauthorized);
}

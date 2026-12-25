// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using System.Security.Authentication;
using System.Security.Claims;
using Common.Application.Exceptions;
using Common.Mediator;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using TrackHub.AuthorityServer.Application.Logins;
using TrackHub.AuthorityServer.Application.Logins.Queries.AuthenticateLogin;
using TrackHub.AuthorityServer.Domain.Interfaces;
using TrackHub.AuthorityServer.Domain.Models;
using TrackHub.AuthorityServer.Web.Helpers;

namespace TrackHub.AuthorityServer.Web.Endpoints;

public sealed class TokenHandler(
    IClientReader clientReader,
    IUserReader userReader,
    IServiceClientPermissionReader serviceClientPermissionReader,
    SubjectValidity subjectValidity,
    LoginMemberships loginMemberships)
{
    public const string AccountExchangeRefused = "The subject token cannot be exchanged for the requested account.";
    private const string SubjectNoLongerValid = "The subject associated with the refresh token is no longer valid.";
    private const string MalformedCredentials = "The email address or password is invalid.";

    public async Task<IResult> Exchange(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest() ??
            throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        if (request.IsAuthorizationCodeGrantType() || request.IsRefreshTokenGrantType())
        {
            return await ExchangeCodeOrRefreshAsync(context, request);
        }

        if (request.IsClientCredentialsGrantType())
        {
            return await ExchangeClientCredentialsAsync(context, request);
        }

        if (request.IsPasswordGrantType())
        {
            return await ExchangePasswordAsync(context, request);
        }

        // Only clients seeded with "tokenExchange": true reach here.
        if (request.IsTokenExchangeGrantType())
        {
            return await ExchangeAccountAsync(context, request);
        }

        throw new InvalidOperationException("The specified grant type is not supported.");
    }

    private async Task<IResult> ExchangeCodeOrRefreshAsync(HttpContext context, OpenIddictRequest request)
    {
        var principal = (await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)).Principal
            ?? throw new NotImplementedException("The specified grant type is not implemented.");

        if (request.IsRefreshTokenGrantType() && !await RefreshedAsync(principal, context.RequestAborted))
        {
            return Refused(OpenIddictConstants.Errors.InvalidGrant, SubjectNoLongerValid);
        }

        return Results.SignIn(principal, properties: null, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    // On refresh the subject is re-validated, so that a deactivated or locked user, or a staff whose
    // credential was revoked, cannot keep exchanging refresh tokens for the token's full lifetime.
    // Security stays the source of truth for roles: the role claim is re-resolved on every refresh,
    // so a role change propagates within one access-token lifetime instead of waiting for a re-login.
    private async Task<bool> RefreshedAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!await IsSubjectStillValidAsync(principal, cancellationToken))
        {
            return false;
        }

        // A session older than the claim is measured from its first renewal instead of ending at once.
        SessionLifetime.Begin(principal, DateTimeOffset.UtcNow);
        await RefreshUserRoleClaimAsync(principal, cancellationToken);
        return true;
    }

    private async Task<IResult> ExchangeClientCredentialsAsync(HttpContext context, OpenIddictRequest request)
    {
        var applicationManager = context.RequestServices.GetRequiredService<IOpenIddictApplicationManager>();
        if (string.IsNullOrEmpty(request.ClientId) || string.IsNullOrEmpty(request.ClientSecret))
        {
            throw new InvalidOperationException("The client credentials are missing.");
        }

        var application = await applicationManager.FindByClientIdAsync(request.ClientId, context.RequestAborted);
        if (application == null || !await applicationManager.ValidateClientSecretAsync(application, request.ClientSecret, context.RequestAborted))
        {
            return Results.Unauthorized();
        }

        var client = await clientReader.GetClientAsync(request.ClientId, context.RequestAborted);
        var subject = client != default && client.UserId.HasValue ? client.UserId.Value.ToString() : request.ClientId;
        var claims = new List<Claim>
        {
            TokenPrincipals.AccessTokenClaim(OpenIddictConstants.Claims.Subject, subject),
            TokenPrincipals.AccessTokenClaim(ClaimTypes.Role, TokenClaims.ServiceRole),
            TokenPrincipals.AccessTokenClaim(TokenClaims.ClientId, request.ClientId),
            TokenPrincipals.AccessTokenClaim(TokenClaims.PrincipalType, TokenClaims.ServiceClient),
        };

        // Bind the token to the tenant the client's permission grants declare, so an
        // account-scoped partner credential cannot reach another account's data.
        var accountScope = await serviceClientPermissionReader.GetAccountScopeAsync(request.ClientId, context.RequestAborted);
        var (accountId, accountError) = ResolveServiceClientAccount(
            request.GetParameter(TokenPrincipals.AccountIdParameter)?.ToString(), accountScope);
        if (accountError is not null)
        {
            return Refused(OpenIddictConstants.Errors.InvalidRequest, accountError);
        }

        if (accountId is { } boundAccountId)
        {
            claims.Add(TokenPrincipals.AccessTokenClaim(TokenClaims.AccountId, boundAccountId.ToString()));
        }

        var principal = TokenPrincipals.Of(claims);
        principal.SetScopes(request.GetScopes());
        return await SignInWithItsResourcesAsync(context, principal);
    }

    private async Task<IResult> ExchangeAccountAsync(HttpContext context, OpenIddictRequest request)
    {
        var subject = ExchangesAccessTokens(request)
            ? (await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)).Principal
            : null;
        var principal = await ExchangeForAccountAsync(subject, TokenPrincipals.RequestedAccountId(request), context.RequestAborted);
        return principal is null
            ? Refused(OpenIddictConstants.Errors.InvalidGrant, AccountExchangeRefused)
            : await SignInWithItsResourcesAsync(context, principal);
    }

    // Shares AuthenticateLoginQuery (lockout) and the authorize endpoint's claims.
    private static async Task<IResult> ExchangePasswordAsync(HttpContext context, OpenIddictRequest request)
    {
        ClaimsPrincipal principal;
        try
        {
            var sender = context.RequestServices.GetRequiredService<ISender>();
            var login = await sender.Send(new AuthenticateLoginQuery(request.Username ?? string.Empty, request.Password ?? string.Empty));
            principal = TokenPrincipals.ForUser(MembershipSelector.Select(login.Memberships, TokenPrincipals.RequestedAccountId(request))!, login.LoginId);
        }
        catch (Exception ex) when (ex is AuthenticationException or ValidationException)
        {
            return Refused(OpenIddictConstants.Errors.InvalidGrant, ex is AuthenticationException ? ex.Message : MalformedCredentials);
        }

        SessionLifetime.Begin(principal, DateTimeOffset.UtcNow);
        principal.SetScopes(request.GetScopes());
        return await SignInWithItsResourcesAsync(context, principal);
    }

    private static async Task<IResult> SignInWithItsResourcesAsync(HttpContext context, ClaimsPrincipal principal)
    {
        await TokenPrincipals.SetResourcesAsync(context, principal);
        return Results.SignIn(principal, properties: null, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static IResult Refused(string error, string description)
        => Results.Forbid(
            authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme],
            properties: new AuthenticationProperties(new Dictionary<string, string?>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description
            }));

    // A token of one membership becomes a token of another membership of the same login. It keeps
    // the subject's scopes except offline_access: the caller renews it by exchanging again.
    internal async Task<ClaimsPrincipal?> ExchangeForAccountAsync(ClaimsPrincipal? subject, Guid? accountId, CancellationToken cancellationToken)
    {
        if (subject is null
            || accountId is null
            || !string.Equals(subject.FindFirst(TokenClaims.PrincipalType)?.Value, TokenClaims.User, StringComparison.Ordinal)
            || !Guid.TryParse(subject.FindFirst(SubjectValidity.LoginIdClaim)?.Value, out var loginId)
            || !await subjectValidity.IsStillValidAsync(subject, cancellationToken))
        {
            return null;
        }

        var memberships = await loginMemberships.ForSignInAsync(loginId, cancellationToken);
        var membership = memberships.FirstOrDefault(m => m.AccountId == accountId);
        if (membership is null)
        {
            return null;
        }

        var principal = TokenPrincipals.ForUser(membership, loginId);
        SessionLifetime.Continue(subject, principal, DateTimeOffset.UtcNow);
        principal.SetScopes(subject.GetScopes().Where(scope => scope != OpenIddictConstants.Scopes.OfflineAccess));
        return principal;
    }

    // The grant serves one exchange: an access token for an access token.
    internal static bool ExchangesAccessTokens(OpenIddictRequest request)
        => string.Equals(request.SubjectTokenType, OpenIddictConstants.TokenTypeIdentifiers.AccessToken, StringComparison.Ordinal)
            && (request.RequestedTokenType is null
                || string.Equals(request.RequestedTokenType, OpenIddictConstants.TokenTypeIdentifiers.AccessToken, StringComparison.Ordinal));

    //   * A client holding a declared platform-wide grant stays UNSCOPED (no claim): a cross-account
    //     grant matches regardless of the token's account, and Security's matcher rejects an
    //     account-bearing token against an unbound grant — so claiming an account here would break
    //     every internal identity (router/syncworker/security/geofence/trip clients).
    //   * A client whose grants all name the same single account gets bound to it.
    //   * A client with grants on several accounts is ambiguous and must name the tenant it wants
    //     through the account_id request parameter; issuing an arbitrary one would silently give a
    //     partner the wrong tenant.
    //   * A client with no account-bound grant at all stays unscoped.
    internal static (Guid? AccountId, string? Error) ResolveServiceClientAccount(
        string? requestedAccountId,
        ServiceClientAccountScopeVm scope)
    {
        if (!string.IsNullOrWhiteSpace(requestedAccountId))
        {
            if (!Guid.TryParse(requestedAccountId, out var requested))
            {
                return (null, "The account_id parameter is not a valid identifier.");
            }

            return scope.AccountIds.Contains(requested)
                ? (requested, null)
                : (null, "The client has no active permission grant for the requested account.");
        }

        if (scope.AllowsCrossAccount || scope.AccountIds.Count == 0)
        {
            return (null, null);
        }

        return scope.AccountIds.Count == 1
            ? (scope.AccountIds.Single(), null)
            : (null, "The client holds grants on several accounts; specify the account_id parameter.");
    }

    internal async Task RefreshUserRoleClaimAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!TokenClaims.IsOfKind(principal, TokenClaims.User) || principal.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        var subject = principal.FindFirst(TokenClaims.UserId)?.Value
            ?? principal.FindFirst(OpenIddictConstants.Claims.Subject)?.Value;
        if (!Guid.TryParse(subject, out var userId))
        {
            return;
        }

        var role = await userReader.GetUserRoleAsync(userId, cancellationToken);
        foreach (var stale in identity.FindAll(ClaimTypes.Role).ToList())
        {
            identity.RemoveClaim(stale);
        }

        if (!string.IsNullOrEmpty(role))
        {
            identity.AddClaim(TokenPrincipals.AccessTokenClaim(ClaimTypes.Role, role));
        }
    }

    internal Task<bool> IsSubjectStillValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
        => subjectValidity.IsStillValidAsync(principal, cancellationToken);
}
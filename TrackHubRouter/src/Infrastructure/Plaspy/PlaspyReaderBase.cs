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

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Common.Domain.Enums;
using Common.Domain.Time;
using TrackHub.Router.Domain.Interfaces;
using TrackHub.Router.Domain.Interfaces.Manager;
using TrackHub.Router.Infrastructure.Plaspy.Helpers;

namespace TrackHub.Router.Infrastructure.Plaspy;

public class PlaspyReaderBase
{
    private readonly ICredentialHttpClientFactory _httpClientFactory;
    private readonly TokenHelper _tokenHelper;
    private CredentialTokenDto _credential;
    private HttpClient _httpClient = null!;
    private string _token = string.Empty;

    protected IHttpClientService HttpClientService { get; }

    public ProtocolType Protocol => ProtocolType.Plaspy;

    protected PlaspyReaderBase(
        ICredentialHttpClientFactory httpClientFactory,
        IHttpClientService httpClientService,
        ICredentialWriter credentialWriter,
        IProviderSessionStore sessionStore)
    {
        HttpClientService = httpClientService;
        _httpClientFactory = httpClientFactory;
        _tokenHelper = new TokenHelper(credentialWriter, sessionStore);
    }

    public async Task Init(CredentialTokenDto credential, CancellationToken cancellationToken = default)
    {
        _credential = credential;
        _httpClient = _httpClientFactory.CreateClientAsync(credential, cancellationToken);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        HttpClientService.Init(_httpClient, $"{ProtocolType.Plaspy}");
        _token = await _tokenHelper.GetTokenAsync(HttpClientService, credential, null, cancellationToken);
    }

    private protected Task<T> GetAsync<T>(string url, CancellationToken cancellationToken)
        where T : class, IPlaspyResponse
        => SendAsync(url, token => HttpClientService.GetAsync<T>(url, Bearer(token), cancellationToken), cancellationToken);

    private protected Task<T> PostAsync<T>(string url, object body, CancellationToken cancellationToken)
        where T : class, IPlaspyResponse
        => SendAsync(url, token =>
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return HttpClientService.PostAsync<T>(url, body, cancellationToken);
        }, cancellationToken);

    // Plaspy reports failures as success:false with HTTP 200; those must never pass as an empty result.
    private async Task<T> SendAsync<T>(string url, Func<string, Task<T?>> send, CancellationToken cancellationToken)
        where T : class, IPlaspyResponse
    {
        var token = _token;
        T? result;
        try
        {
            result = await send(token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            var renewed = await _tokenHelper.GetTokenAsync(HttpClientService, _credential, token, cancellationToken);
            Interlocked.CompareExchange(ref _token, renewed, token);
            result = await send(renewed);
        }

        return result is null or { Success: false }
            ? throw new InvalidOperationException($"Plaspy API error calling '{url}': {result?.Error ?? "empty response"}")
            : result;
    }

    // Location times are wall-clock times in the API user's profile zone. Only an administrator can read
    // it; a refusal (403, or success:false) falls back to UTC, cached briefly so a transient refusal heals. Network
    // failures propagate, like the read they precede.
    private static readonly ConcurrentDictionary<(Guid CredentialId, string Username), (TimeZoneInfo Zone, DateTimeOffset Until)> UserZones = new();
    private static readonly TimeSpan UserZoneTtl = TimeSpan.FromDays(1);
    private static readonly TimeSpan FallbackZoneTtl = TimeSpan.FromHours(1);

    private protected async Task<TimeZoneInfo> UserZoneAsync(CancellationToken cancellationToken)
    {
        var key = (_credential.CredentialId, _credential.Username);
        if (UserZones.TryGetValue(key, out var cached) && cached.Until > DateTimeOffset.UtcNow)
        {
            return cached.Zone;
        }

        try
        {
            var users = await GetAsync<UsersResponse>("api/users", cancellationToken);
            var zone = AccountTimeZone.For(users.Users?
                .FirstOrDefault(user => string.Equals(user.Email, _credential.Username, StringComparison.OrdinalIgnoreCase))?.TimeZone).Zone;
            UserZones[key] = (zone, DateTimeOffset.UtcNow + UserZoneTtl);
            return zone;
        }
        catch (Exception exception) when (exception is InvalidOperationException
            or HttpRequestException { StatusCode: HttpStatusCode.Forbidden })
        {
            UserZones[key] = (TimeZoneInfo.Utc, DateTimeOffset.UtcNow + FallbackZoneTtl);
            return TimeZoneInfo.Utc;
        }
    }

    private static Dictionary<string, string> Bearer(string token) => new() { ["Authorization"] = $"Bearer {token}" };
}

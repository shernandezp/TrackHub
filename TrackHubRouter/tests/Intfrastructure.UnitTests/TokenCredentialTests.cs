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

using Common.Domain.Enums;
using TrackHub.Router.Domain.Records;
using TrackHub.Router.Infrastructure.Common;
using TrackHub.Router.Infrastructure.Common.Helpers;

namespace TrackHub.Router.Infrastructure.Tests;

[TestFixture]
public class TokenCredentialTests
{
    private const string Token = "api-token";

    private static string Answer(HttpRequestMessage request)
        => request.RequestUri!.Query.Contains("token/login") ? """{"eid":"session","user":"fleet","uid":1}"""
            : request.RequestUri.Query.Contains("search_items") ? """{"items":[],"totalItemsCount":0}"""
            : request.RequestUri.AbsolutePath.Contains("/fleet/") ? """{"data":[],"pagination":{"endCursor":"","hasNextPage":false}}"""
            : """{"result":[]}""";

    [TestCase(ProtocolType.Flespi, "FlespiToken api-token")]
    [TestCase(ProtocolType.Samsara, "Bearer api-token")]
    [TestCase(ProtocolType.Wialon, "\"token\":\"api-token\"")]
    public async Task Ping_SendsTheKeyAsTheApiToken(ProtocolType protocol, string expected)
    {
        using var handler = new RecordingHttpHandler();
        handler.Route((request, _) => Answer(request));
        var factory = new Mock<ICredentialHttpClientFactory>();
        factory.Setup(f => f.CreateClientAsync(It.IsAny<CredentialTokenDto>(), It.IsAny<CancellationToken>())).Returns(() => handler.CreateClient("https://api.example/"));
        IConnectivityTester tester = protocol switch
        {
            ProtocolType.Flespi => new Flespi.ConnectivityTester(factory.Object, new HttpClientService()),
            ProtocolType.Samsara => new Samsara.ConnectivityTester(factory.Object, new HttpClientService()),
            _ => new Wialon.ConnectivityTester(factory.Object, new HttpClientService(), new ProviderSessionStore()),
        };

        await tester.Ping(new CredentialTokenDto(Guid.NewGuid(), "https://api.example", "user", "unused", Token, null, null, null, null, null), CancellationToken.None);

        var (request, body) = handler.Requests[0];
        Assert.That($"{request.Headers.Authorization} {Uri.UnescapeDataString(body)}", Does.Contain(expected));
    }
}

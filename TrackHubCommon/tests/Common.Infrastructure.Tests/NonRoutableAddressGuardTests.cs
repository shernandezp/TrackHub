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

using Common.Domain.Http;
using Common.Infrastructure.Http;
using FluentAssertions;

namespace Common.Infrastructure.Tests;

public sealed class NonRoutableAddressGuardTests
{
    [Theory]
    [InlineData("http://127.0.0.1:1/")]
    [InlineData("http://localhost:1/")]
    public async Task A_refused_host_is_recognisable_through_the_client_wrapping(string url)
    {
        using var client = new HttpClient(new SocketsHttpHandler { ConnectCallback = NonRoutableAddressGuard.ConnectCallback() });

        var thrown = await Record.ExceptionAsync(() => client.GetAsync(url, TestContext.Current.CancellationToken));

        thrown.Should().BeAssignableTo<HttpRequestException>();
        NonRoutableHostException.Caused(thrown).Should().BeTrue();
    }

    [Fact]
    public void An_unrelated_failure_is_not_a_refusal()
        => NonRoutableHostException.Caused(new HttpRequestException("timeout", new IOException())).Should().BeFalse();
}

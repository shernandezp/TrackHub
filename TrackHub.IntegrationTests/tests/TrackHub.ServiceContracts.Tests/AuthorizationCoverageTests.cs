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

using System.Reflection;
using Common.Application.Attributes;
using Common.Mediator;

namespace TrackHub.ServiceContracts.Tests;

[TestFixture]
public class AuthorizationCoverageTests
{
    private static readonly string[] BeforeSignIn = ["AuthenticateStaffQuery", "AuthenticateLoginQuery"];

    private static readonly string[] PermissionChecks =
        ["IsValidServiceQuery", "IsValidServiceForResourceQuery", "IsInRoleQuery", "GetUserNameQuery", "AuthorizeQuery", "AuthorizeUserQuery"];

    private static readonly string[] SentOnlyByTheRoutersOwnJobs =
        ["SyncOperatorTransporterActivityCommand", "GetPositionsByOperatorCommand", "SyncOperatorDevicesCommand", "SyncPositionCommand", "RecordOperatorHealthCommand"];

    [Test]
    public void EveryRequest_SaysWhoMaySendIt()
    {
        var requests = Directory.GetFiles(AppContext.BaseDirectory, "TrackHub.*.Application.dll")
            .Select(Assembly.LoadFrom)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsAbstract: false, IsInterface: false }
                && type.GetInterfaces().Any(i => i == typeof(IRequest) || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
            .ToList();

        Assert.That(requests, Is.Not.Empty);
        Assert.That(
            requests.Where(type => !type.IsDefined(typeof(AuthorizeAttribute), true)).Select(type => type.Name)
                .Except([.. BeforeSignIn, .. PermissionChecks, .. SentOnlyByTheRoutersOwnJobs]),
            Is.Empty);
    }
}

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

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TrackHub.Reporting.Web.Endpoints;

namespace Web.UnitTests;

// A Program.cs missing a registration still STARTS and answers /health; the failure only appears
// on the first request that touches a cross-service client. Nothing else in a suite can catch
// that — the application tests mock the cross-service clients and the contract tests build the schema over
// mocks. This is the only place the real container is ever constructed.
[TestFixture]
public sealed class ContainerValidationTests
{
    // Anchored on a public Web type rather than Program: Program is generated from top-level
    // statements and making it addressable would mean editing production code to satisfy a test.
    private sealed class ReportingFactory : WebApplicationFactory<BasicReports>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            // ValidateOnBuild walks every registered descriptor and fails if any constructor
            // dependency is unregistered. ValidateScopes catches a singleton capturing a scoped
            // service — here that would share one report request's scope with the next.
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });

            return base.CreateHost(builder);
        }
    }

    [Test]
    public void RealWebRegistrations_BuildAValidContainer()
    {
        using var factory = new ReportingFactory();

        // Touching Services forces host construction, which is where ValidateOnBuild runs.
        Assert.DoesNotThrow(() => _ = factory.Services);
    }

    // The pipeline takes classifiers as an optional enumerable, so ValidateOnBuild cannot notice a
    // missing one: report refusals (4xx) would then be logged as unhandled errors.
    [Test]
    public void ReportRefusals_AreClassifiedAsExpectedOutcomes()
    {
        using var factory = new ReportingFactory();

        Assert.That(factory.Services.GetServices<Common.Application.Interfaces.IExpectedOutcomeClassifier>(),
            Has.Some.InstanceOf<ReportRefusalClassifier>());
    }
}

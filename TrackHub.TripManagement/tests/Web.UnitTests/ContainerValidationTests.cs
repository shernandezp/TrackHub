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

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TrackHub.TripManagement.Domain.Constants;
using TrackHub.TripManagement.Domain.Interfaces;
using TrackHub.TripManagement.Web.Endpoints;

namespace Web.UnitTests;

// DI container validation (ValidateOnBuild/ValidateScopes) over the real Web registrations.
// A missing registration does not stop the service starting or answering /health; it surfaces
// only on the first request that needs it, as an opaque "Unexpected Execution Error".
// Nothing else in the suite can catch it: the application tests mock these interfaces, and
// the contract tests build the GraphQL schema over Mock.Of<ISender>(). This is the only place the
// real container is ever constructed.
[TestFixture]
public sealed class ContainerValidationTests
{
    // Anchored on PublicTrips rather than Program: Program is generated from top-level statements
    // and making it addressable would mean editing production code purely to satisfy a test.
    private sealed class TripManagementFactory(string? routingProvider = null) : WebApplicationFactory<PublicTrips>
    {
        // The routing provider is chosen by configuration
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            if (routingProvider is not null)
            {
                builder.UseSetting("AppSettings:Routing:Provider", routingProvider);
            }
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            // ValidateOnBuild walks every registered descriptor and fails if any constructor
            // dependency is unregistered. ValidateScopes catches a singleton capturing a scoped
            // service, which in this module would silently share a request-scoped DbContext
            // between the two hosted jobs.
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
        using var factory = new TripManagementFactory();

        // Touching Services forces host construction, which is where ValidateOnBuild runs.
        Assert.DoesNotThrow(() => _ = factory.Services);
    }

    [Test]
    public void TheLocalRoutingProvider_BuildsAValidContainerAndOffersTheStopOrderMatrix()
    {
        using var factory = new TripManagementFactory(RoutePlanProviders.Local);
        using var scope = factory.Services.CreateScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<IRoutingProvider>().Name, Is.EqualTo(RoutePlanProviders.Local));
            Assert.That(scope.ServiceProvider.GetService<IRouteMatrixProvider>(), Is.Not.Null);
        });
    }

    [Test]
    public void TheDefaultRoutingProvider_OffersNoStopOrderMatrix()
    {
        using var factory = new TripManagementFactory();
        using var scope = factory.Services.CreateScope();

        Assert.That(scope.ServiceProvider.GetService<IRouteMatrixProvider>(), Is.Null);
    }
}

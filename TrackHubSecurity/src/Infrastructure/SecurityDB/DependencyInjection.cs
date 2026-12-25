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

using Common.Application.Interfaces;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Identity;
using TrackHub.Security.Infrastructure.Interfaces;
using TrackHub.Security.Infrastructure.Readers;
using TrackHub.Security.Infrastructure.Writers;
using Common.Application.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationDbContext(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = Common.Infrastructure.DatabaseConnectionStrings.GetRequiredConnectionString(configuration, "Security");


        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            options.UseNpgsql(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
            options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        });

        services.AddSingleton<IGraphQLClientFactory, Common.Infrastructure.GraphQLClientFactory>();
        services.AddScoped<IIdentityService, IdentityService>();

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IActionReader, ActionReader>();
        services.AddScoped<IClientReader, ClientReader>();
        services.AddScoped<IClientWriter, ClientWriter>();
        services.AddScoped<IStaffIdentityReader, StaffIdentityReader>();
        services.AddScoped<IStaffIdentityWriter, StaffIdentityWriter>();
        services.AddScoped<ILoginPasswordStore, LoginPasswordStore>();
        services.AddScoped<IAtomicSave, AtomicSave>();
        services.AddScoped<IOutboxReader, OutboxReader>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddSingleton<IOutboxSignal, NoOutboxSignal>(); // the web host replaces it with the dispatcher's trigger
        services.AddScoped<IPolicyReader, PolicyReader>();
        services.AddScoped<IResourceReader, ResourceReader>();
        services.AddScoped<IResourceActionPolicyWriter, ResourceActionPolicyWriter>();
        services.AddScoped<IResourceActionPolicyReader, ResourceActionPolicyReader>();
        services.AddScoped<IResourceActionRoleWriter, ResourceActionRoleWriter>();
        services.AddScoped<IResourceActionRoleReader, ResourceActionRoleReader>();
        services.AddScoped<IRoleReader, RoleReader>();
        services.AddScoped<IServiceClientPermissionReader, ServiceClientPermissionReader>();
        services.AddScoped<IServiceClientPermissionWriter, ServiceClientPermissionWriter>();
        services.AddScoped<IUserPolicyWriter, UserPolicyWriter>();
        services.AddScoped<IUserPolicyReader, UserPolicyReader>();
        services.AddScoped<IUserWriter, UserWriter>();
        services.AddScoped<IUserReader, UserReader>();
        services.AddScoped<IUserRoleWriter, UserRoleWriter>();
        services.AddScoped<IMembershipReader, MembershipReader>();
        services.AddScoped<IMembershipWriter, MembershipWriter>();
        services.AddScoped<IUserRoleReader, UserRoleReader>();

        services.AddDiscoveredModules(typeof(ApplicationDbContext).Assembly, configuration);

        return services;
    }
}

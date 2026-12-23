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
using Ardalis.GuardClauses;
using Common.Application;
using Common.Web.Transformers;
using Scalar.AspNetCore;
using TrackHub.Router.Web.BackgroundServices;
using TrackHub.Router.Web.GraphQL;
using TrackHub.Router.Web.GraphQL.Mutation;
using TrackHub.Router.Web.GraphQL.Query;

var builder = WebApplication.CreateBuilder(args);

builder.AddTrackHubSerilog();
builder.AddTrackHubDataProtection();

var allowedCORSOrigins = builder.Configuration.GetAllowedCorsOrigins();
Guard.Against.NullOrEmpty(allowedCORSOrigins, message: $"Allowed Origins configuration for CORS not loaded");

builder.Services.AddApplicationServices();
builder.Services.AddAppManagerContext();
builder.Services.AddAppTelemetryContext();
builder.Services.AddGeofenceManagerContext();
builder.Services.AddAppTripManagementContext();
builder.Services.AddCommonContext(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddWebServices();
builder.Services.AddSingleton<Common.Application.Interfaces.IExpectedOutcomeClassifier, RouterRefusalClassifier>();
builder.Services.AddHealthChecks();

// Shared TrackHub GraphQL hardening + the Router-specific error filters.
builder.Services.AddTrackHubGraphQLServer<Query, Mutation>(builder.Environment.IsDevelopment())
    .AddErrorFilter<GeocodingErrorFilter>()
    .AddErrorFilter<OperatorSyncErrorFilter>()
    .AddErrorFilter<ProviderCapabilityErrorFilter>()
    .AddErrorFilter<ProviderHostErrorFilter>();

builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

builder.Services.AddCors(options => options
    .AddPolicy("AllowFrontend",
        builder => builder
                    .WithOrigins(allowedCORSOrigins)
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials()));

builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365 * 2);
    options.IncludeSubDomains = true;
    options.Preload = true;
});

// Runs the manual syncs the trigger accepts, off the request thread.
builder.Services.AddHostedService<SyncDispatchService>();

var app = builder.Build();

app.UseExceptionHandler(options => { });

// The REST surface description and its interactive explorer are development aids only.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHeaderPropagation();

app.UseCors("AllowFrontend");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHealthChecks("/health");
app.UseStaticFiles();

// Explicit: WebApplication would auto-insert these, but authentication must not depend on
// pipeline inference.
app.UseAuthentication();
app.UseAuthorization();

app.MapEndpoints(Assembly.GetExecutingAssembly());

app.MapGraphQL().RequireAuthorization();

app.Run();

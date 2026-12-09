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

using System.Reflection;
using Ardalis.GuardClauses;
using Common.Application;
using TrackHub.Reporting.Domain.Options;

var builder = WebApplication.CreateBuilder(args);

builder.AddTrackHubSerilog();
builder.AddTrackHubDataProtection();

var allowedCORSOrigins = builder.Configuration.GetAllowedCorsOrigins();
Guard.Against.NullOrEmpty(allowedCORSOrigins, message: $"Allowed Origins configuration for CORS not loaded");

// Configurable export limits. Bound from AppSettings:Reporting and registered as a
// singleton so Domain helpers (ExcelHelper) and the GPS reports can take it by constructor.
builder.Services.AddSingleton(
    builder.Configuration.GetSection("AppSettings:Reporting").Get<ReportingLimitsOptions>()
    ?? new ReportingLimitsOptions());

builder.Services.AddApplicationServices();
builder.Services.AddReportsContext(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddWebServices();
// Coded report refusals are logged as outcomes, not faults.
builder.Services.AddSingleton<Common.Application.Interfaces.IExpectedOutcomeClassifier, TrackHub.Reporting.Web.Endpoints.ReportRefusalClassifier>();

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
builder.Services.AddControllers();

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler(options => { });

app.UseHeaderPropagation();

app.UseCors("AllowFrontend");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHealthChecks("/health");
app.UseHttpsRedirection();
app.UseStaticFiles();

// Explicit: WebApplication would auto-insert these, but authentication must not depend on
// pipeline inference.
app.UseAuthentication();
app.UseAuthorization();

app.MapEndpoints(Assembly.GetExecutingAssembly());

app.Run();

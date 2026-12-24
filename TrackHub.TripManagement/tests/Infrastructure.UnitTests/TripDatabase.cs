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

using Common.Testing;
using Microsoft.EntityFrameworkCore;
using TrackHub.TripManagement.Infrastructure.TripDB;

namespace Infrastructure.UnitTests;

internal static class TripDatabase
{
    internal static async Task<ThrowawayDatabase> CreateAsync()
    {
        var database = await ThrowawayDatabase.CreateAsync("trip_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);
        await using var context = Context(database);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE SCHEMA app;
            CREATE TABLE app.users (id uuid, username text, accountid uuid, active boolean);
            CREATE TABLE app.transporters (id uuid, accountid uuid);
            CREATE TABLE app.groups (id bigint, active boolean);
            CREATE TABLE app.transporter_group (transporterid uuid, groupid bigint);
            CREATE TABLE app.user_group (userid uuid, groupid bigint);
            """);
        await context.Database.MigrateAsync();
        return database;
    }

    internal static string RoadSchemaScript()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TrackHub.slnx")))
        {
            directory = directory.Parent;
        }
        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Repository root not found (no ancestor containing TrackHub.slnx)."),
            "TrackHub.Deployment", "scripts", "sql", "road-schema.sql");
    }

    internal static ApplicationDbContext Context(ThrowawayDatabase database)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(database.ConnectionString, o => o.UseNetTopologySuite())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options);
}

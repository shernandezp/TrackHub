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
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using TrackHub.Security.Infrastructure;

namespace Infrastructure.UnitTests;

[TestFixture]
internal class SharedLoginsMigrationTests
{
    private const string PreviousMigration = "20261106220146_StaffRename";
    private const string Migration = "20261224065504_SharedLogins";
    private const string ServerScript = "2026-12-24-shared-logins.sql";
    private const string RoleGuard = "current_user <> 'trackhub'";

    private static readonly Guid Verified = Guid.NewGuid();
    private static readonly Guid Unverified = Guid.NewGuid();
    private static readonly DateTimeOffset LockedUntil = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly List<ThrowawayDatabase> _databases = [];

    [TearDown]
    public async Task TearDown()
    {
        foreach (var database in _databases)
        {
            await database.DisposeAsync();
        }

        _databases.Clear();
    }

    [Test]
    public async Task Migration_MovesEveryCredentialToALogin_AndASecondRunChangesNothing()
    {
        var database = await OldShapeDatabaseAsync();

        await MigrateAsync(database, null);
        await AssertCredentialsMovedAsync(database);

        await MigrateAsync(database, null);
        await AssertCredentialsMovedAsync(database);
    }

    [Test]
    public async Task ServerScript_LeavesTheShapeTheMigrationLeaves_AndIsSafeToRunTwice()
    {
        var script = await ReadServerScriptAsync();
        var migrated = await OldShapeDatabaseAsync();
        await MigrateAsync(migrated, null);
        var scripted = await OldShapeDatabaseAsync();

        await ExecuteAsync(scripted, script);
        await AssertCredentialsMovedAsync(scripted);
        Assert.That(await DescribeAsync(scripted), Is.EqualTo(await DescribeAsync(migrated)));

        await ExecuteAsync(scripted, script);
        await AssertCredentialsMovedAsync(scripted);
    }

    [Test]
    public async Task Down_RestoresTheCredentialColumns_AndRefusesOnceALoginIsShared()
    {
        var database = await OldShapeDatabaseAsync();
        await MigrateAsync(database, null);

        await MigrateAsync(database, PreviousMigration);
        Assert.That(
            await ScalarAsync<string>(database, $"SELECT emailaddress FROM security.users WHERE id = '{Verified}'"),
            Is.EqualTo("ana@mail.com"));

        await MigrateAsync(database, null);
        await ExecuteAsync(database, $"""
            INSERT INTO security.users (id, username, firstname, lastname, active, accountid, integrationuser, securitystamp, loginid, "Created", "LastModified")
            SELECT gen_random_uuid(), 'ana', 'Ana', 'Lopez', true, gen_random_uuid(), false, gen_random_uuid(), loginid, now(), now()
            FROM security.users WHERE id = '{Verified}';
            """);

        await Assert.ThrowsAsync<PostgresException>(() => MigrateAsync(database, PreviousMigration));
    }

    private async Task<ThrowawayDatabase> OldShapeDatabaseAsync()
    {
        var database = await ThrowawayDatabase.CreateAsync("security_tests") ?? throw new IgnoreException(ThrowawayDatabase.Unavailable);
        _databases.Add(database);

        await MigrateAsync(database, PreviousMigration);
        await ExecuteAsync(database, $"""
            INSERT INTO security.users
                (id, username, password, emailaddress, firstname, lastname, active, loginattempts, lockeduntil, verified,
                 accountid, integrationuser, securitystamp, "Created", "CreatedBy", "LastModified")
            VALUES
                ('{Verified}', 'ana', 'hash-ana', 'ana@mail.com', 'Ana', 'Lopez', true, 3, '{LockedUntil:O}', now(),
                 gen_random_uuid(), false, gen_random_uuid(), '2026-01-02T03:04:05Z', 'seed', now()),
                ('{Unverified}', 'luis', 'hash-luis', 'luis@mail.com', 'Luis', 'Rojas', true, 0, NULL, NULL,
                 gen_random_uuid(), false, gen_random_uuid(), now(), NULL, now());
            """);
        return database;
    }

    private static async Task AssertCredentialsMovedAsync(ThrowawayDatabase database)
    {
        await using var context = NewContext(database);
        var users = await context.Users.Include(u => u.Login).ToDictionaryAsync(u => u.UserId);
        var ana = users[Verified];
        var luis = users[Unverified];

        Assert.Multiple(() =>
        {
            Assert.That(context.Logins.Count(), Is.EqualTo(2));
            Assert.That(ana.Login.EmailAddress, Is.EqualTo("ana@mail.com"));
            Assert.That(ana.Login.Password, Is.EqualTo("hash-ana"));
            Assert.That(ana.Login.LoginAttempts, Is.EqualTo(3));
            Assert.That(ana.Login.LockedUntil, Is.EqualTo(LockedUntil));
            Assert.That(ana.Login.ResetRequired, Is.False, "an existing user keeps signing in with the same password");
            Assert.That(ana.Login.Created, Is.EqualTo(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));
            Assert.That(ana.Login.CreatedBy, Is.EqualTo("seed"));
            Assert.That(ana.Active, Is.True);
            Assert.That(ana.LinkPending, Is.False);
            Assert.That(luis.Login.EmailAddress, Is.EqualTo("luis@mail.com"));
            Assert.That(luis.Active, Is.False, "a user that was never verified could not sign in before either");
        });
    }

    private static ApplicationDbContext NewContext(ThrowawayDatabase database)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(database.ConnectionString).Options);

    private static async Task MigrateAsync(ThrowawayDatabase database, string? target)
    {
        await using var context = NewContext(database);
        await context.GetService<IMigrator>().MigrateAsync(target);
    }

    private static async Task<string> ReadServerScriptAsync()
    {
        var path = FindServerScript() ?? throw new IgnoreException($"tools/updates/{ServerScript} is not beside this checkout.");
        var script = await File.ReadAllTextAsync(path);
        var guardEnd = script.IndexOf('\n');

        Assert.That(script[..guardEnd], Does.Contain(RoleGuard), "the first statement stops a run under the wrong role");
        Assert.That(script, Does.Not.Contain("__EFMigrationsHistory"));

        // The throwaway database belongs to the test's own role, so the guard is checked, not run.
        return script[guardEnd..];
    }

    private static string? FindServerScript()
    {
        for (var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "tools", "updates", ServerScript);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static async Task<IReadOnlyList<string>> DescribeAsync(ThrowawayDatabase database)
    {
        const string sql = """
            SELECT 'column ' || table_name || '.' || column_name || ' ' || data_type || ' ' || is_nullable
                   || ' ' || coalesce(character_maximum_length::text, '-') || ' ' || coalesce(column_default, '-')
            FROM information_schema.columns
            WHERE table_schema = 'security' AND table_name IN ('users', 'logins')
            UNION ALL
            SELECT 'index ' || indexdef FROM pg_indexes WHERE schemaname = 'security' AND tablename IN ('users', 'logins')
            UNION ALL
            SELECT 'constraint ' || conname || ' ' || pg_get_constraintdef(oid)
            FROM pg_constraint WHERE conrelid IN ('security.users'::regclass, 'security.logins'::regclass)
            ORDER BY 1
            """;

        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync())
        {
            lines.Add(reader.GetString(0));
        }

        return lines;
    }

    private static async Task ExecuteAsync(ThrowawayDatabase database, string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<T?> ScalarAsync<T>(ThrowawayDatabase database, string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T?)await command.ExecuteScalarAsync();
    }
}

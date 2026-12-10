using Npgsql;

namespace Common.Testing;

public sealed class ThrowawayDatabase : IAsyncDisposable
{
    public const string ConnectionVariable = "TRACKHUB_TEST_POSTGRES";
    public const string Unavailable = $"No local PostgreSQL answered (set {ConnectionVariable}, or run the local instance).";

    private readonly string _admin;
    private readonly string _name;

    private ThrowawayDatabase(string admin, string name)
    {
        _admin = admin;
        _name = name;
        ConnectionString = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
    }

    public string ConnectionString { get; }

    /// <summary>A fresh database on the developer's server, or null when no server answers.</summary>
    public static async Task<ThrowawayDatabase?> CreateAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var admin = await FindServerAsync(cancellationToken);
        if (admin is null)
        {
            return null;
        }

        var database = new ThrowawayDatabase(admin, $"{prefix}_{Guid.NewGuid():N}");
        await ExecuteAsync(admin, $"CREATE DATABASE \"{database._name}\"", cancellationToken);
        return database;
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await ExecuteAsync(_admin, $"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)", CancellationToken.None);
    }

    private static async Task<string?> FindServerAsync(CancellationToken cancellationToken)
    {
        string?[] candidates =
        [
            Environment.GetEnvironmentVariable(ConnectionVariable),
            "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=super;Timeout=3",
            "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres;Timeout=3",
        ];

        foreach (var candidate in candidates.Where(c => !string.IsNullOrWhiteSpace(c)))
        {
            try
            {
                await using var connection = new NpgsqlConnection(candidate);
                await connection.OpenAsync(cancellationToken);
                return candidate;
            }
            catch (NpgsqlException)
            {
            }
        }
        return null;
    }

    private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

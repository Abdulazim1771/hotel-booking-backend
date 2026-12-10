using Npgsql;

namespace Reservations.Tests.Support;

/// <summary>
/// A throwaway PostgreSQL database with the schema scripts applied and no development fixtures.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public const string ConnectionVariable = "RESERVATIONS_TEST_POSTGRES";

    private readonly string name = $"reservations_test_{Guid.NewGuid():N}";

    public static string? AdminConnectionString =>
        Environment.GetEnvironmentVariable(ConnectionVariable) is { Length: > 0 } value ? value : null;

    public string ConnectionString { get; private set; } = "";
    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var admin = AdminConnectionString
            ?? throw new InvalidOperationException($"Set {ConnectionVariable} to run PostgreSQL tests.");
        await using (var connection = new NpgsqlConnection(admin))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await create.ExecuteNonQueryAsync();
        }

        ConnectionString = new NpgsqlConnectionStringBuilder(admin) { Database = name, MaxPoolSize = 100 }.ConnectionString;
        DataSource = NpgsqlDataSource.Create(ConnectionString);

        var scripts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Database"), "*.sql")
            .Where(path => !Path.GetFileName(path).Contains("-development-"))
            .Order(StringComparer.Ordinal);
        foreach (var script in scripts)
            await ExecuteAsync(await File.ReadAllTextAsync(script));
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {name} WITH (FORCE)", connection);
        await drop.ExecuteNonQueryAsync();
    }
}

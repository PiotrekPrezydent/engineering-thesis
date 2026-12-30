using System.Data;
using Dara.MigrationService.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dara.Database.IntegrationTests.SqlServer;

// the database of one test, dropped at its end
public sealed class SqlDatabase : IAsyncDisposable
{
    private readonly LocalDbInstance _instance;

    internal SqlDatabase(LocalDbInstance instance, ModuleSchema module, string name, string connectionString)
    {
        _instance = instance;
        Module = module;
        Name = name;
        ConnectionString = connectionString;
    }

    public ModuleSchema Module { get; }
    public string Name { get; }
    public string ConnectionString { get; }

    public DbContextOptions Options => MigrationDatabases.SqlServerOptions(ConnectionString);

    public DbContext NewContext() => Module.NewContext(ConnectionString);

    public async Task ExecuteAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = CreateCommand(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    // the rows as text, a null as "null"
    public async Task<IReadOnlyList<string[]>> ReadAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = CreateCommand(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        var rows = new List<string[]>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            rows.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "null" : reader.GetValue(i).ToString()!).ToArray());

        return rows;
    }

    private static SqlCommand CreateCommand(SqlConnection connection, string sql, (string Name, object? Value)[] parameters)
    {
        var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            var parameter = command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            // the default type of a time is rounded to 3 ms
            if (value is DateTime)
                parameter.SqlDbType = SqlDbType.DateTime2;
        }

        return command;
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearPool(new SqlConnection(ConnectionString));
        await _instance.DropAsync(Name);
    }
}

using Microsoft.Data.SqlClient;
using Dara.Measurements.Common;

namespace Dara.Measurements.Servers;

// the sql server of the measurements and the four databases of one series on it. Their names begin with Dara_Measurements_
// and the id of the series, so the program never touches Dara_<Module> of a developer on the same server
public sealed class SqlServer
{
    public const string Variable = "DARA_MEASUREMENTS_SQL";
    public static readonly string[] Modules = ["Identity", "Authorization", "Groups", "Plugins"];

    private static readonly string[] Queues = ["OutboxMessages", "InboxMessages", "InternalCommands"];

    private readonly SqlConnectionStringBuilder _server;

    private SqlServer(SqlConnectionStringBuilder server)
    {
        _server = server;
    }

    public bool IsLocalDb => _server.DataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase);

    // only from a variable of the process: a password in it never reaches a file or the command line
    public static SqlServer FromEnvironment()
    {
        var text = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(text))
            throw new Refusal($"no {Variable}: set it to the connection string of a sql server, without a database");

        try
        {
            return new SqlServer(new SqlConnectionStringBuilder(text) { InitialCatalog = "" });
        }
        catch (ArgumentException e)
        {
            throw new Refusal($"{Variable} is not a connection string: {e.Message}");
        }
    }

    public static string DatabaseOf(string seriesId, string module) => $"Dara_Measurements_{seriesId}_{module}";

    public string ConnectionString(string? database = null)
    {
        return new SqlConnectionStringBuilder(_server.ConnectionString) { InitialCatalog = database ?? "" }.ConnectionString;
    }

    public async Task<string> VersionAsync(CancellationToken cancellationToken)
    {
        try
        {
            var row = (await QueryAsync(null, "SELECT CAST(SERVERPROPERTY('Edition') AS nvarchar(200)), CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(200))",
                r => $"{r.GetString(0)} {r.GetString(1)}", cancellationToken))[0];
            return IsLocalDb ? $"LocalDB, {row}" : row;
        }
        catch (SqlException e)
        {
            throw new Refusal($"the sql server of {Variable} does not answer: {e.Message}");
        }
    }

    public async Task<bool> HasDatabasesAsync(string seriesId, CancellationToken cancellationToken)
    {
        var names = await QueryAsync(null, "SELECT name FROM sys.databases", r => r.GetString(0), cancellationToken);
        return Modules.All(m => names.Contains(DatabaseOf(seriesId, m), StringComparer.OrdinalIgnoreCase));
    }

    // empty databases; the files of a LocalDB go to the given folder, by default it puts them into the profile of the user
    public async Task CreateDatabasesAsync(string seriesId, string localDbFolder, CancellationToken cancellationToken)
    {
        await DropDatabasesAsync(seriesId, cancellationToken);
        if (IsLocalDb)
            Directory.CreateDirectory(localDbFolder);

        foreach (var name in Modules.Select(m => DatabaseOf(seriesId, m)))
        {
            var files = "";
            if (IsLocalDb)
            {
                var path = Path.Combine(localDbFolder, name).Replace("'", "''");
                files = $" ON (NAME = [{name}], FILENAME = '{path}.mdf') LOG ON (NAME = [{name}_log], FILENAME = '{path}_log.ldf')";
            }

            await ExecuteAsync($"CREATE DATABASE [{name}]{files}", cancellationToken);
        }
    }

    public async Task DropDatabasesAsync(string seriesId, CancellationToken cancellationToken)
    {
        SqlConnection.ClearAllPools();
        foreach (var name in Modules.Select(m => DatabaseOf(seriesId, m)))
            await ExecuteAsync($"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}] END",
                cancellationToken);
    }

    // the modules tell each other about clients, plugins and settings through their queues, so an empty queue everywhere
    // means that the whole server knows the same
    public Task WaitForEmptyQueuesAsync(string seriesId, CancellationToken cancellationToken)
    {
        var counts = Modules.SelectMany(m => Queues.Select(q => $"(SELECT COUNT(*) FROM [{DatabaseOf(seriesId, m)}].dbo.[{q}] WHERE ProcessedDate IS NULL)"));
        var sql = $"SELECT {string.Join(" + ", counts)}";
        var emptyInRow = 0;
        return Wait.UntilAsync("empty queues of the modules", TimeSpan.FromMinutes(3), async () =>
        {
            var left = (await QueryAsync(null, sql, r => r.GetInt32(0), cancellationToken))[0];
            emptyInRow = left == 0 ? emptyInRow + 1 : 0;
            return emptyInRow >= 5;
        }, cancellationToken);
    }

    public async Task<List<T>> QueryAsync<T>(string? database, string sql, Func<SqlDataReader, T> read, CancellationToken cancellationToken,
        params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString(database));
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(read(reader));
        return rows;
    }

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(ConnectionString());
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

using System.Collections.Concurrent;
using Dara.Database.IntegrationTests.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

[assembly: AssemblyFixture(typeof(LocalDbInstance))]

namespace Dara.Database.IntegrationTests.SqlServer;

// an instance of SQL Server LocalDB only for these tests, made before the first test and deleted after the last one; the
// instances of the developer are never touched. Without LocalDB the tests are skipped, but not in CI: its green run promises
// that they passed
public sealed class LocalDbInstance : IAsyncLifetime
{
    private const string Name = "DaraTests";
    // without a name of the program ef adds its own, so its connections have another pool and a dropped database waits 3 s for
    // them; the time of a command is long, because a computer busy with other tests may be slow and no test measures it
    private const string MasterConnectionString =
        $@"Server=(localdb)\{Name};Integrated Security=true;TrustServerCertificate=true;Connect Timeout=60;Command Timeout=120;Application Name={Name}";

    private static readonly TimeSpan OtherRunTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OtherRunPollInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan FilesInUseTimeout = TimeSpan.FromSeconds(30);

    // the delete command leaves the system databases and logs of the instance here, about 60 MB
    private static readonly string InstanceFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft", "Microsoft SQL Server Local DB", "Instances", Name);

    // the default place of the files is the profile of the user
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"dara-tests-database-{Guid.NewGuid():N}");
    private readonly ConcurrentDictionary<ModuleSchema, Lazy<Task<string>>> _migrated = new();
    private readonly SemaphoreSlim _creating = new(1);
    // GitHub Actions sets it, like most other services
    private static bool IsCi => Environment.GetEnvironmentVariable("CI") == "true";

    private FileStream? _onlyRun;
    private string? _skipReason;

    public async ValueTask InitializeAsync()
    {
        if (!await LocalDbCommand.IsInstalledAsync())
        {
            _skipReason = "SQL Server LocalDB is not installed (no program sqllocaldb), so nothing checks the database here";
            if (IsCi)
                throw new InvalidOperationException(_skipReason);
            return;
        }

        _onlyRun = await WaitForOtherRunAsync();
        // what a killed run left
        await DeleteInstanceAsync();

        Directory.CreateDirectory(_folder);
        var (exitCode, output) = await LocalDbCommand.RunAsync("create", Name, "-s");
        if (exitCode != 0)
            throw new InvalidOperationException($"LocalDB did not start the instance {Name}: {output}");

        // when the computer runs short of memory the server gives its own back and then queries wait for it, up to a minute
        await ExecuteAsync("EXEC sp_configure 'show advanced options', 1; RECONFIGURE; EXEC sp_configure 'min server memory (MB)', 1024; RECONFIGURE");
    }

    // a database of one test with every migration of the module; the migrations run once and each test gets a copy
    public async Task<SqlDatabase> CreateDatabaseAsync(ModuleSchema module)
    {
        Assert.SkipWhen(_skipReason is not null, _skipReason ?? "");

        var migrated = await _migrated.GetOrAdd(module, m => new Lazy<Task<string>>(() => MigrateAsync(m))).Value;
        var name = NewName(module);
        File.Copy(DataFile(migrated), DataFile(name));
        File.Copy(LogFile(migrated), LogFile(name));
        await ExecuteAsync($"CREATE DATABASE [{name}] ON (FILENAME = '{DataFile(name)}'), (FILENAME = '{LogFile(name)}') FOR ATTACH");

        return new SqlDatabase(this, module, name, ConnectionStringOf(name));
    }

    // without any table, for tests that apply the migrations themselves
    public async Task<SqlDatabase> CreateEmptyDatabaseAsync(ModuleSchema module)
    {
        Assert.SkipWhen(_skipReason is not null, _skipReason ?? "");

        var name = NewName(module);
        // two at once compete for the model database of the server
        await _creating.WaitAsync();
        try
        {
            await ExecuteAsync($"CREATE DATABASE [{name}] ON (NAME = data, FILENAME = '{DataFile(name)}') LOG ON (NAME = log, FILENAME = '{LogFile(name)}')");
        }
        finally
        {
            _creating.Release();
        }

        return new SqlDatabase(this, module, name, ConnectionStringOf(name));
    }

    internal async Task DropAsync(string database)
    {
        await ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]");
    }

    public async ValueTask DisposeAsync()
    {
        if (_onlyRun is null)
            return;

        SqlConnection.ClearAllPools();
        await DeleteInstanceAsync();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
        await _onlyRun.DisposeAsync();
    }

    // the name of the files of a detached database that has all migrations
    private async Task<string> MigrateAsync(ModuleSchema module)
    {
        var database = await CreateEmptyDatabaseAsync(module);
        await using (var context = module.NewContext(database.ConnectionString))
            await context.Database.MigrateAsync();

        SqlConnection.ClearPool(new SqlConnection(database.ConnectionString));
        await ExecuteAsync($"ALTER DATABASE [{database.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; EXEC sp_detach_db '{database.Name}'");
        return database.Name;
    }

    // one instance has one name, so a second run on this computer waits for the first one
    private static async Task<FileStream> WaitForOtherRunAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), "dara-tests-database.lock");
        using var timeoutCts = new CancellationTokenSource(OtherRunTimeout);
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && !timeoutCts.IsCancellationRequested)
            {
                await Task.Delay(OtherRunPollInterval, CancellationToken.None);
            }
        }
    }

    // both commands fail when there is no instance
    private static async Task DeleteInstanceAsync()
    {
        await LocalDbCommand.RunAsync("stop", Name, "-k");
        await LocalDbCommand.RunAsync("delete", Name);

        // a stopped server closes its files a moment later
        using var timeoutCts = new CancellationTokenSource(FilesInUseTimeout);
        while (Directory.Exists(InstanceFolder))
        {
            try
            {
                Directory.Delete(InstanceFolder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && !timeoutCts.IsCancellationRequested)
            {
                await Task.Delay(OtherRunPollInterval, CancellationToken.None);
            }
        }
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(MasterConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string NewName(ModuleSchema module) => $"{module.Name}_{Guid.NewGuid():N}";

    private static string ConnectionStringOf(string database) =>
        new SqlConnectionStringBuilder(MasterConnectionString) { InitialCatalog = database }.ConnectionString;

    private string DataFile(string database) => Path.Combine(_folder, $"{database}.mdf");

    private string LogFile(string database) => Path.Combine(_folder, $"{database}.ldf");
}

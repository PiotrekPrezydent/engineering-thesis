using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Dara.Measurements.Common;

namespace Dara.Measurements.Servers;

// Dara.Storage.Api, Dara.MigrationService and Dara.Api on free ports of this computer, with databases, secrets and files
// of one series only. The work folder has the logs, the files of the clients and the secrets that the databases need
// after a break; RemoveAsync takes all of it away
public sealed class ServerStack : IAsyncDisposable
{
    public const string AdminLogin = "measurements";

    // settings of the servers that differ from appsettings.json; the environment table of the thesis has to list them
    public static readonly IReadOnlyDictionary<string, string> ChangedSettings = new SortedDictionary<string, string>
    {
        ["ASPNETCORE_ENVIRONMENT"] = "Production",
        ["Auth__ClientCodePermitsPerMinute"] = "100000",
        ["Auth__JoinCodePermitsPerMinute"] = "100000",
        ["Auth__PasswordPermitsPerMinute"] = "1000",
        ["Auth__PromptPermitsPerMinute"] = "100000",
        ["Logging__LogLevel__Default"] = "Warning",
        ["Logging__LogLevel__Dara.Modules.Groups.Infrastructure.AgentRuns.Planning"] = "Information"
    };

    private readonly SqlServer _sql;
    private readonly ServerBuild _build;
    private readonly string _seriesId;
    private readonly List<ServerProcess> _processes = [];

    public ServerStack(SqlServer sql, ServerBuild build, string seriesId)
    {
        _sql = sql;
        _build = build;
        _seriesId = seriesId;
        WorkFolder = WorkFolderOf(seriesId);
    }

    public string WorkFolder { get; }
    public Uri Url { get; private set; } = new("http://127.0.0.1");
    public string AdminPassword { get; private set; } = "";
    public string ApiLogPath => LogPath("Dara.Api");
    public string GroupsDatabase => SqlServer.DatabaseOf(_seriesId, "Groups");

    public static string WorkFolderOf(string seriesId) => Path.Combine(Path.GetTempPath(), "dara-measurements", seriesId);

    // keepData: go on with the databases of an earlier start of the series when they are still there; true when they were
    public async Task<bool> StartAsync(bool keepData, IReadOnlyDictionary<string, string>? apiEnvironment, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(WorkFolder);
        var secretsPath = Path.Combine(WorkFolder, "secrets.json");
        var kept = keepData && File.Exists(secretsPath) && await _sql.HasDatabasesAsync(_seriesId, cancellationToken);
        var secrets = kept ? JsonSerializer.Deserialize<Secrets>(await File.ReadAllTextAsync(secretsPath, cancellationToken))! : Secrets.Create();
        if (!kept)
        {
            await _sql.CreateDatabasesAsync(_seriesId, Path.Combine(WorkFolder, "db"), cancellationToken);
            await File.WriteAllTextAsync(secretsPath, JsonSerializer.Serialize(secrets), cancellationToken);
        }

        AdminPassword = secrets.AdminPassword;
        var storageUrl = $"http://127.0.0.1:{FreePort()}";
        var environment = new Dictionary<string, string>(ChangedSettings)
        {
            ["DOTNET_ENVIRONMENT"] = "Production",
            ["ConnectionStrings__Dara"] = _sql.ConnectionString(),
            ["Jwt__SigningKey"] = Secrets.Random(48),
            ["Modules__Groups__ApiKeyProtection__Key"] = secrets.ApiKeyProtection,
            ["Storage__ApiKeys__0"] = secrets.StorageKey,
            ["Storage__Root"] = Path.Combine(WorkFolder, "storage"),
            ["Storage__DefaultServer__Url"] = storageUrl + "/dara-plugins",
            // the storage server of the series is on this computer, a private address works only when it is listed
            ["Modules__Plugins__Outbound__AllowedPrivateHosts__0"] = new Uri(storageUrl).Authority,
            ["ServerAdminLogin"] = AdminLogin,
            ["ServerAdminEmail"] = AdminLogin + "@dara.local",
            ["ServerAdminPassword"] = secrets.AdminPassword,
            ["Seed__Providers__Gemini__ApiKey"] = ""
        };
        foreach (var module in SqlServer.Modules)
            environment["ConnectionStrings__" + module] = _sql.ConnectionString(SqlServer.DatabaseOf(_seriesId, module));

        // the api looks for plugins of the storage server when it starts, so the storage server is first
        var storage = Start(_build.Storage, ["--urls", storageUrl], environment);
        await WaitForAnswerAsync(storage, new Uri(storageUrl), _ => true, cancellationToken);

        await using (var migration = ServerProcess.Start(_build.Migration, [], environment, LogPath("Dara.MigrationService")))
            await migration.WaitForSuccessAsync(cancellationToken);

        foreach (var (name, value) in apiEnvironment ?? new Dictionary<string, string>())
            environment[name] = value;

        var port = FreePort();
        Url = new Uri($"http://127.0.0.1:{port}");
        var api = Start(_build.Api, ["--urls", $"http://localhost:{port}"], environment);
        await WaitForAnswerAsync(api, new Uri(Url, "/health"), status => status == HttpStatusCode.OK, cancellationToken);
        return kept;
    }

    public async Task StopAsync()
    {
        foreach (var process in Enumerable.Reverse(_processes))
            await process.DisposeAsync();
        _processes.Clear();
    }

    public async Task RemoveAsync(CancellationToken cancellationToken)
    {
        await StopAsync();
        await RemoveAsync(_sql, _seriesId, cancellationToken);
    }

    public static async Task RemoveAsync(SqlServer sql, string seriesId, CancellationToken cancellationToken)
    {
        await sql.DropDatabasesAsync(seriesId, cancellationToken);
        var folder = WorkFolderOf(seriesId);
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    private ServerProcess Start(string program, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment)
    {
        var process = ServerProcess.Start(program, arguments, environment, LogPath(Path.GetFileNameWithoutExtension(program)));
        _processes.Add(process);
        return process;
    }

    private string LogPath(string name) => Path.Combine(WorkFolder, name + ".log");

    private static async Task WaitForAnswerAsync(ServerProcess process, Uri address, Func<HttpStatusCode, bool> isReady, CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        await Wait.UntilAsync($"answer of {process.Name}", TimeSpan.FromMinutes(2), async () =>
        {
            process.ThrowIfEnded();
            try
            {
                using var response = await http.GetAsync(address, cancellationToken);
                return isReady(response.StatusCode);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return false;
            }
        }, cancellationToken);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed record Secrets(string AdminPassword, string ApiKeyProtection, string StorageKey)
    {
        public static Secrets Create() => new(Random(24), Random(32), Random(32));

        public static string Random(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
    }
}

using System.Net.Http.Json;
using Dara.Clients.Core;
using Dara.Clients.Core.Events;
using Dara.Clients.Core.Plugins;
using Dara.Server.SystemTests.ClientServer;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts.Auth;

namespace Dara.Server.SystemTests.Clients;

// a device with the client library (Dara.Clients.Core) as the cli uses it: its own data folder (state.json, plugins/),
// registered or signed in with a code of the account panel; every event of the library is recorded for the asserts
public sealed class CoreTestClient : IAsyncDisposable
{
    // plugins are downloaded, loaded and confirmed in the background while other hosts of the run work too
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly AppHubTestHost _host;
    private readonly string? _name;
    private readonly List<DaraClientEvent> _events = [];

    private CoreTestClient(AppHubTestHost host, string login, string? name)
    {
        _host = host;
        _name = name;
        Login = login;
        DataFolder = Path.Combine(Path.GetTempPath(), "system-tests-client-" + Guid.NewGuid().ToString("N"));
        FilesFolder = Path.Combine(DataFolder, "files");
        Directory.CreateDirectory(FilesFolder);
        Client = CreateClient();
    }

    public string Login { get; }

    // the name the client registered with, the participant name in orchestration
    public string? Name => _name;

    // the folder of the instance; the test plugin writes its files in FilesFolder inside it
    public string DataFolder { get; }
    public string FilesFolder { get; }
    public string PluginsFolder => Path.Combine(DataFolder, "plugins");

    public DaraClient Client { get; private set; }
    public Guid ClientId => Client.ClientId ?? throw new InvalidOperationException($"{Login} is not signed in");
    public Guid UserId => Client.UserId ?? throw new InvalidOperationException($"{Login} is not signed in");

    // a new account with this device as its first client (a registration code of the panel), connected and known to
    // every module when this returns
    public static async Task<CoreTestClient> RegisterAsync(AppHubTestHost host, string login, string name, CancellationToken cancellationToken)
    {
        await host.RegisterAsync(login);
        var cookie = await host.SignInAccountAsync(login);
        var codeResponse = await host.RequestRegistrationCodeAsync(cookie);
        await AppHubTestHost.EnsureAsync(codeResponse, $"registration code of {login}");
        var code = (await codeResponse.Content.ReadFromJsonAsync<ClientCodeResponse>(cancellationToken))!;

        var device = new CoreTestClient(host, login, name);
        var result = await device.Client.RegisterAsync(code.Code, cancellationToken);
        Assert.True(result.Succeeded, result.Error);
        await device.WhenConnectedAsync();
        await host.WaitForClientAsync(device.UserId, device.ClientId);
        return device;
    }

    // an existing client of an account (a seeded one) signs in with a login code of the panel
    public static async Task<CoreTestClient> SignInAsync(AppHubTestHost host, string login, string password, Guid clientId, CancellationToken cancellationToken)
    {
        var response = await host.LoginAsync(new LoginRequest(login, password));
        await AppHubTestHost.EnsureAsync(response, $"account sign-in of {login}");
        var cookie = AppHubTestHost.SessionCookie(response);
        var codeResponse = await host.RequestLoginCodeAsync(cookie, clientId);
        await AppHubTestHost.EnsureAsync(codeResponse, $"login code of {login}");
        var code = (await codeResponse.Content.ReadFromJsonAsync<ClientCodeResponse>(cancellationToken))!;

        var device = new CoreTestClient(host, login, null);
        var result = await device.Client.LoginAsync(code.Code, cancellationToken);
        Assert.True(result.Succeeded, result.Error);
        await device.WhenConnectedAsync();
        return device;
    }

    // the panel of the account of this device
    public async Task<PanelTestClient> PanelAsync()
    {
        return new PanelTestClient(_host, await _host.SignInAccountAsync(Login));
    }

    // the app is closed and started again on the same folder: the session comes from state.json, the plugins from
    // plugins/; the events of the closed client are forgotten. whileStopped changes the folder while no client runs
    public async Task RestartAsync(CancellationToken cancellationToken, Action? whileStopped = null)
    {
        await Client.DisposeAsync();
        lock (_events)
            _events.Clear();

        whileStopped?.Invoke();

        Client = CreateClient();
        Assert.True(await Client.StartAsync(cancellationToken), "the restarted client found no session in its state");
        await WhenConnectedAsync();
    }

    public IReadOnlyList<T> Received<T>() where T : class
    {
        lock (_events)
        {
            return _events.OfType<T>()
                .Concat(_events.OfType<HubNotificationReceived>().Select(n => n.Payload).OfType<T>())
                .ToList();
        }
    }

    // an event of the library, or a notification of the hub as its payload
    public async Task<T> WaitForAsync<T>(Func<T, bool> match, string description) where T : class
    {
        T? found = null;
        await ModulesHost.WaitUntilAsync(() =>
        {
            found = Received<T>().FirstOrDefault(match);
            return Task.FromResult(found != null);
        }, $"{description} at {Login}", Timeout);
        return found!;
    }

    // the installation as the library loaded it, after the synchronization that follows the last change
    public async Task<InstallationView> WaitForInstallationAsync(Func<InstallationView, bool> match, string description)
    {
        InstallationView? found = null;
        await ModulesHost.WaitUntilAsync(() =>
        {
            found = Client.Plugins.FirstOrDefault(match);
            return Task.FromResult(found != null);
        }, $"{description} at {Login}", Timeout);
        return found!;
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();

        // a collectible load context lets the file go only after a collection
        GC.Collect();
        GC.WaitForPendingFinalizers();
        try
        {
            Directory.Delete(DataFolder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the temporary folder is left behind, nothing of the test depends on it
        }
    }

    private DaraClient CreateClient()
    {
        var client = new DaraClient(new DaraClientOptions(_host.Http.BaseAddress!, DataFolder) { ClientName = _name });
        client.EventRaised += e =>
        {
            lock (_events)
                _events.Add(e);
        };
        return client;
    }

    private Task WhenConnectedAsync()
    {
        return ModulesHost.WaitUntilAsync(() => Task.FromResult(Client.IsConnected), $"hub connection of {Login}", Timeout);
    }
}

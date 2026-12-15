using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Connection;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Plugins.Execution.InProcess;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Clients.Sdk.Steps;
using Dara.Contracts.Hub;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk;

// the client of one device for any app (the console now, a desktop or mobile app later): its session, its hub
// connection, its http api and everything worth showing as one stream of events; the app only passes commands in and
// shows the events
public sealed class DaraClient : IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly ClientSession _session;
    private readonly HubConnector _hub;
    private readonly PluginRuntime _plugins;
    private readonly StepExecutor _steps;
    private readonly ILogger _logger;

    public DaraClient(DaraClientOptions options, ILoggerFactory? loggerFactory = null, IClientStateStore? stateStore = null)
    {
        Options = options;
        var loggers = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = loggers.CreateLogger<DaraClient>();
        _http = new HttpClient { BaseAddress = options.ServerUrl };
        _session = new ClientSession(_http, stateStore ?? new FileClientStateStore(options.DataFolder), loggers.CreateLogger<ClientSession>());
        _session.Ended += (code, reason) => Raise(new SessionEnded(code, reason));
        Api = new DaraApi(new DaraHttpClient(_http, _session));
        var contexts = new InProcessPluginExecutor.SharedContexts();
        _plugins = new PluginRuntime(Api, new PluginFileStore(options.DataFolder), PluginExecutionMode.InProcess,
            (_, _) => new InProcessPluginExecutor(contexts), Raise, loggers.CreateLogger<PluginRuntime>());
        _steps = new StepExecutor(_plugins, Api, Raise, loggers.CreateLogger<StepExecutor>());
        _hub = new HubConnector(new Uri(options.ServerUrl, HubSettings.Name), _session,
            new HubNotifications(Raise, OnPluginsChanged, OnToolCallAssigned), Raise, OnConnected, loggers.CreateLogger<HubConnector>());
    }

    public DaraClientOptions Options { get; }
    public DaraApi Api { get; }
    public bool IsSignedIn => _session.IsSignedIn;
    public Guid? UserId => _session.UserId;
    public Guid? ClientId => _session.ClientId;
    public bool IsConnected => _hub.IsConnected;

    // the installations of this client after the last synchronization of the plugins
    public IReadOnlyList<InstallationView> Plugins => _plugins.Installations;

    // raised on the thread that saw it; a handler that throws is logged and does not stop the client
    public event Action<DaraClientEvent>? EventRaised;

    // a client with a session in its state goes on with it and connects by itself; a server that is down is tried again
    // in the background. False without a session: the app asks for a code
    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Options.DataFolder);
        if (!await _session.ResumeAsync(cancellationToken))
            return false;

        await ConnectOrKeepTryingAsync(cancellationToken);
        return true;
    }

    // a registration code of the account panel makes this device a new client of the account; then it connects
    public async Task<SignInResult> RegisterAsync(string code, CancellationToken cancellationToken = default)
    {
        await _hub.DisconnectAsync(cancellationToken);
        var result = await _session.RegisterAsync(code, Options.Kind, Options.AppType, Options.Name, cancellationToken);
        if (result.Succeeded)
            await ConnectOrKeepTryingAsync(cancellationToken);

        return result;
    }

    // a login code of the account panel for a client registered before; then it connects
    public async Task<SignInResult> LoginAsync(string code, CancellationToken cancellationToken = default)
    {
        await _hub.DisconnectAsync(cancellationToken);
        var result = await _session.LoginAsync(code, cancellationToken);
        if (result.Succeeded)
            await ConnectOrKeepTryingAsync(cancellationToken);

        return result;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        await _hub.DisconnectAsync(cancellationToken);
        await _session.LogoutAsync(cancellationToken);
        await _plugins.ClearAsync();
        Raise(new SessionEnded(null, "signed out"));
    }

    // asks for a synchronization of the plugins (it also runs on every connection and on every signal of the hub)
    public void SyncPlugins()
    {
        _plugins.RequestSync();
    }

    // waits until no synchronization of the plugins runs or is asked for
    public Task WhenPluginsSyncedAsync(CancellationToken cancellationToken = default)
    {
        return _plugins.WhenIdleAsync(cancellationToken);
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSignedIn)
            throw new InvalidOperationException("sign in first");

        await _hub.ConnectAsync(cancellationToken);
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        return _hub.DisconnectAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _hub.DisposeAsync();
        await _steps.DisposeAsync();
        await _plugins.DisposeAsync();
        _http.Dispose();
    }

    // a failed first try is already an event, the connection loop goes on in the background
    private async Task ConnectOrKeepTryingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _hub.ConnectAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("The first try to connect failed: {Message}", e.Message);
        }
    }

    // calls that waited while the client was away are read after the plugins
    private void OnConnected()
    {
        _plugins.RequestSync();
        _steps.RequestFetch();
    }

    private void OnPluginsChanged()
    {
        _plugins.RequestSync();
    }

    private void OnToolCallAssigned()
    {
        _steps.RequestFetch();
    }

    // waits until the tool calls read so far ended and their results were sent
    public Task WhenStepsDoneAsync(CancellationToken cancellationToken = default)
    {
        return _steps.WhenIdleAsync(cancellationToken);
    }

    private void Raise(DaraClientEvent clientEvent)
    {
        try
        {
            EventRaised?.Invoke(clientEvent);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "A handler of {Event} failed", clientEvent.GetType().Name);
        }
    }
}

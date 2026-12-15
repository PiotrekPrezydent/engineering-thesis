using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Connection;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Execution.InProcess;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Clients.Sdk.ToolCalls;
using Dara.Contracts.Hub;
using Dara.Contracts.Identity.Values;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk;

// the client of one device for any app (the console now, a desktop or mobile app later) and the only door of the app:
// its session, its hub connection, its http api and everything worth showing as one stream of events; the app only
// passes commands in and shows the events. A PluginHost also synchronizes its plugins and runs its tool calls in the
// executor its options choose; a Basic client has neither and only shows the signals of its tool calls. All state lives
// in the instance, so two clients run side by side in one process
public sealed class DaraClient : IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly ClientSession _session;
    private readonly HubConnector _hub;
    private readonly PluginRuntime? _plugins;
    private readonly ToolCallRunner? _toolCalls;
    private readonly ILogger _logger;

    public DaraClient(DaraClientOptions options, ILoggerFactory? loggerFactory = null, IClientStateStore? stateStore = null)
    {
        Options = options;
        var loggers = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = loggers.CreateLogger<DaraClient>();
        _http = new HttpClient { BaseAddress = options.ServerUrl };
        _session = new ClientSession(_http, stateStore ?? new FileClientStateStore(options.DataFolder), loggers.CreateLogger<ClientSession>());
        _session.Ended += OnSessionEnded;
        Api = new DaraApi(new DaraHttpClient(_http, _session));

        if (options.Kind == ClientKinds.PluginHost)
        {
            _plugins = new PluginRuntime(Api, new PluginFileStore(options.DataFolder), options.PluginExecution,
                CreateExecutorFactory(options), Raise, OnPluginsSynced, loggers.CreateLogger<PluginRuntime>());
            _toolCalls = new ToolCallRunner(_plugins, Api, Raise, loggers.CreateLogger<ToolCallRunner>());
        }

        var notifications = _plugins is null
            ? new HubNotifications(Raise, null, null)
            : new HubNotifications(Raise, _plugins.RequestSync, _toolCalls!.RequestFetch);
        _hub = new HubConnector(new Uri(options.ServerUrl, HubSettings.Name), _session, notifications, Raise, OnConnected,
            loggers.CreateLogger<HubConnector>());
    }

    public DaraClientOptions Options { get; }
    public DaraApi Api { get; }
    public bool IsSignedIn => _session.IsSignedIn;
    public Guid? UserId => _session.UserId;
    public Guid? ClientId => _session.ClientId;
    public bool IsConnected => _hub.IsConnected;

    // the installations of this client after the last synchronization of the plugins; none for a Basic client
    public IReadOnlyList<InstallationView> Plugins => _plugins?.Installations ?? [];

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

    // the plugins stop (their processes too) and nothing stays loaded; the files stay for the next session
    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        await _hub.DisconnectAsync(cancellationToken);
        await _session.LogoutAsync(cancellationToken);
        if (_plugins != null)
            await _plugins.ClearAsync();
        Raise(new SessionEnded(null, "signed out"));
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

    // asks for a synchronization of the plugins (it also runs on every connection and on every signal of the hub)
    public void SyncPlugins()
    {
        _plugins?.RequestSync();
    }

    // waits until no synchronization of the plugins runs or is asked for
    public Task WhenPluginsSyncedAsync(CancellationToken cancellationToken = default)
    {
        return _plugins?.WhenIdleAsync(cancellationToken) ?? Task.CompletedTask;
    }

    // waits until the tool calls read so far ended and their answers were sent
    public Task WhenToolCallsDoneAsync(CancellationToken cancellationToken = default)
    {
        return _toolCalls?.WhenIdleAsync(cancellationToken) ?? Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await _hub.DisposeAsync();
        if (_toolCalls != null)
            await _toolCalls.DisposeAsync();
        if (_plugins != null)
            await _plugins.DisposeAsync();
        _http.Dispose();
    }

    // the executor of one installation in the mode of the options
    private static Func<Guid, string, IPluginExecutor> CreateExecutorFactory(DaraClientOptions options)
    {
        switch (options.PluginExecution)
        {
            case PluginExecutionMode.InProcess:
                var contexts = new InProcessPluginExecutor.SharedContexts();
                return (_, _) => new InProcessPluginExecutor(contexts);
            default:
                throw new NotSupportedException($"the plugin execution {options.PluginExecution} is not supported yet");
        }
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

    // the signals of the break are lost: the manifest first, then the calls that waited (they wait for the plugins)
    private void OnConnected()
    {
        _plugins?.RequestSync();
        _toolCalls?.RequestFetch();
    }

    // a call that waited for a release loaded a moment ago runs now
    private void OnPluginsSynced()
    {
        _toolCalls?.RequestFetch();
    }

    // the server refused the session (a revoked client, an expired refresh): the plugins stop as after a sign-out
    private void OnSessionEnded(string? code, string reason)
    {
        Raise(new SessionEnded(code, reason));
        if (_plugins != null)
            _ = ClearPluginsAsync(_plugins);
    }

    private async Task ClearPluginsAsync(PluginRuntime plugins)
    {
        try
        {
            await plugins.ClearAsync();
        }
        catch (Exception e)
        {
            _logger.LogWarning("The plugins did not stop cleanly after the end of the session: {Message}", e.Message);
        }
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

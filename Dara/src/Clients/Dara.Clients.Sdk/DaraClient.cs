using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Connection;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Execution.InProcess;
using Dara.Clients.Sdk.Plugins.Execution.Isolated;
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
// in the instance, so two clients run side by side in one process, each with a data folder of its own: the first sign-in
// or start takes the folder until DisposeAsync, and another client on it gets InstanceInUseException
public sealed class DaraClient : IAsyncDisposable
{
    private static readonly TimeSpan RefreshGrace = TimeSpan.FromSeconds(5);

    private readonly HttpClient _http;
    private readonly InstanceLock _instance;
    private readonly ClientSession _session;
    private readonly HubConnector _hub;
    private readonly PluginRuntime? _plugins;
    private readonly ToolCallRunner? _toolCalls;
    private readonly KillOnCloseJob? _pluginJob;
    private readonly ILogger _logger;
    private int _disposed;

    // throws ArgumentException for a server without TLS on another computer, unless AllowInsecureHttp of the options is set
    public DaraClient(DaraClientOptions options, ILoggerFactory? loggerFactory = null, IClientStateStore? stateStore = null)
    {
        if (!options.AllowInsecureHttp && !DaraClientOptions.IsSecure(options.ServerUrl))
            throw new ArgumentException($"{options.ServerUrl} sends the tokens and the plugins as plain text; use https or set "
                + $"{nameof(DaraClientOptions.AllowInsecureHttp)}", nameof(options));

        Options = options;
        _instance = new InstanceLock(options.DataFolder);
        var loggers = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = loggers.CreateLogger<DaraClient>();
        _http = new HttpClient { BaseAddress = options.ServerUrl };
        _session = new ClientSession(_http, stateStore ?? new FileClientStateStore(options.DataFolder), loggers.CreateLogger<ClientSession>());
        _session.Ended += OnSessionEnded;
        Api = new DaraApi(new DaraHttpClient(_http, _session));

        if (options.Kind == ClientKinds.PluginHost)
        {
            _pluginJob = CreatePluginJob(options);
            _plugins = new PluginRuntime(Api, new PluginFileStore(options.DataFolder), options.PluginExecution,
                CreateExecutorFactory(options, loggers), Raise, TimeProvider.System, loggers.CreateLogger<PluginRuntime>());
            _toolCalls = new ToolCallRunner(_plugins, Api, new ToolCallJournal(options.DataFolder), options.ToolCallTimeout, Raise,
                TimeProvider.System, loggers.CreateLogger<ToolCallRunner>());
        }

        var notifications = _plugins is null
            ? new HubNotifications(Raise, null, null, null)
            : new HubNotifications(Raise, OnPluginsChanged, _toolCalls!.RequestFetch, _toolCalls!.Withdraw);
        _hub = new HubConnector(new Uri(options.ServerUrl, HubSettings.Name), _session, notifications, Raise, OnConnected,
            loggers.CreateLogger<HubConnector>());
    }

    public DaraClientOptions Options { get; }
    public DaraApi Api { get; }
    public bool IsSignedIn => _session.IsSignedIn;
    public Guid? UserId => _session.UserId;
    public Guid? ClientId => _session.ClientId;
    public bool IsConnected => _hub.IsConnected;

    // the installations of this client after the last synchronization of the plugins; none without a session and for a
    // Basic client
    public IReadOnlyList<InstallationView> Plugins => IsSignedIn ? _plugins?.Installations ?? [] : [];

    // raised on the thread that saw it, so events come from several threads at once: an app with a UI thread passes them
    // on to it. The client waits for the handler; one that throws is logged and does not stop the client
    public event Action<DaraClientEvent>? EventRaised;

    // a client with a session in its state goes on with it and connects by itself; a server that is down is tried again
    // in the background. False without a session or when the server refused the saved one: the app asks for a code. Like
    // every sign-in, throws InstanceInUseException while another client works in the data folder
    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        _instance.Acquire();
        if (!await _session.ResumeAsync(cancellationToken))
            return false;

        await ConnectOrKeepTryingAsync(cancellationToken);
        return _session.UserId is not null;
    }

    // a registration code of the account panel makes this device a new client of the account; then it connects. A refused
    // code changes nothing: the session and the connection from before stay
    public Task<SignInResult> RegisterAsync(string code, CancellationToken cancellationToken = default)
    {
        return SwitchSessionAsync(() => _session.RegisterAsync(code, Options.Kind, Options.AppType, Options.Name, cancellationToken), cancellationToken);
    }

    // a login code of the account panel for a client registered before; then it connects. A refused code changes nothing
    public Task<SignInResult> LoginAsync(string code, CancellationToken cancellationToken = default)
    {
        return SwitchSessionAsync(() => _session.LoginAsync(code, cancellationToken), cancellationToken);
    }

    // the calls get a cancel, the plugins stop (their processes too) and nothing stays loaded; the files stay for the next
    // session
    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        await _hub.DisconnectAsync(cancellationToken);
        try
        {
            await _session.LogoutAsync(cancellationToken);
        }
        finally
        {
            // the session is gone here in any case
            _toolCalls?.InterruptAll();
            if (_plugins != null)
                await _plugins.ClearAsync();
            Raise(new SessionEnded(null, "signed out"));
        }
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
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        await _hub.DisposeAsync();
        if (_toolCalls != null)
            await _toolCalls.DisposeAsync();
        if (_plugins != null)
            await _plugins.DisposeAsync();
        _pluginJob?.Dispose();
        await _session.WhenRefreshedAsync(RefreshGrace);
        _http.Dispose();
        _instance.Dispose();
    }

    // the job object that ends the plugin processes with the app; only on Windows, elsewhere a plugin process watches the app
    private static KillOnCloseJob? CreatePluginJob(DaraClientOptions options)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        return options.PluginExecution == PluginExecutionMode.InProcess ? null : KillOnCloseJob.Create();
    }

    // the executor of one installation in the mode of the options; an isolated one works in
    // <DataFolder>/plugin-work/<installationId>
    private Func<Guid, string, IPluginExecutor> CreateExecutorFactory(DaraClientOptions options, ILoggerFactory loggers)
    {
        switch (options.PluginExecution)
        {
            case PluginExecutionMode.InProcess:
                var contexts = new InProcessPluginExecutor.SharedContexts();
                return (_, _) => new InProcessPluginExecutor(contexts);
            case PluginExecutionMode.Isolated or PluginExecutionMode.IsolatedConsole:
                var command = options.PluginProcessCommand is { Count: > 0 } given ? given : PluginProcess.DefaultCommand();
                var workFolder = Path.Combine(options.DataFolder, "plugin-work");
                var hasWindow = options.PluginExecution == PluginExecutionMode.IsolatedConsole && OperatingSystem.IsWindows();
                var job = _pluginJob;
                var logger = loggers.CreateLogger<IsolatedPluginExecutor>();
                return (installationId, pluginName) => new IsolatedPluginExecutor(installationId, pluginName, command,
                    Path.Combine(workFolder, installationId.ToString()), hasWindow, job, OnPluginProcessExited, logger);
            default:
                throw new ArgumentOutOfRangeException(nameof(options), options.PluginExecution, "an unknown plugin execution");
        }
    }

    // a process that ended too often leaves its installation Failed until the next synchronization
    private void OnPluginProcessExited(PluginProcessExited exited)
    {
        if (!exited.WillRestart)
            _plugins?.MarkFailed(exited.InstallationId, $"the plugin process ended too often (last exit code {exited.ExitCode})");

        Raise(exited);
    }

    // the code first, the connection only after the server took it
    private async Task<SignInResult> SwitchSessionAsync(Func<Task<SignInResult>> signIn, CancellationToken cancellationToken)
    {
        _instance.Acquire();
        var result = await signIn();
        if (!result.Succeeded)
            return result;

        // the code is spent, so a cancel no longer keeps the connection of the old session
        await _hub.DisconnectAsync(CancellationToken.None);
        await ConnectOrKeepTryingAsync(cancellationToken);
        return result;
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

    // the signal comes to every client of the account
    private void OnPluginsChanged(Guid clientId)
    {
        if (clientId == ClientId)
            _plugins?.RequestSync();
    }

    // the signals of the break are lost: the manifest first, then the calls that waited (they wait for the plugins)
    private void OnConnected()
    {
        _plugins?.RequestSync();
        _toolCalls?.RequestFetch();
    }

    // the server refused the session (a revoked client, an expired refresh): the calls and the plugins stop as after a
    // sign-out, but the event does not wait for the end of their processes
    private void OnSessionEnded(string? code, string reason)
    {
        _toolCalls?.InterruptAll();
        if (_plugins != null)
            _ = ClearPluginsAsync(_plugins);
        Raise(new SessionEnded(code, reason));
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

using Dara.Clients.Desktop.Startup;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Identity.Values;
using Dara.Contracts.Notifications;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Desktop.Device;

// the device this window is: its client, what the views show of it and the ways in and out. The server and the name of a
// DaraClient are fixed, so another address means another client, one at a time; it keeps the data folder also while the
// window asks for a code, so a second program on the same folder learns at once that it is taken. The views read Status,
// Plugins and Activity from any thread; Changed comes on the thread that saw the change
public sealed class DeviceSession : IAsyncDisposable
{
    private static readonly TimeSpan SignInLimit = TimeSpan.FromSeconds(30);
    // a saved session is known at once, only the first connection takes long when the server is down
    private static readonly TimeSpan SavedSessionWait = TimeSpan.FromMilliseconds(400);

    private readonly string _dataFolder;
    private readonly WindowSettings _settings;
    private readonly ActivityLog _activity;
    private readonly TimeProvider _time;
    private readonly ILoggerFactory _loggers;
    private readonly ILogger _logger;

    // one start, sign-in or sign-out at a time
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly CancellationTokenSource _closing = new();
    private readonly Lock _gate = new();
    private Task? _start;
    private volatile DaraClient? _client;
    private volatile DeviceStatus _status;

    public DeviceSession(LaunchOptions launch, TimeProvider time, ILoggerFactory loggers)
    {
        _dataFolder = launch.DataFolder;
        _time = time;
        _loggers = loggers;
        _logger = loggers.CreateLogger<DeviceSession>();
        _settings = new WindowSettings(_dataFolder, _logger);
        _activity = new ActivityLog(time);

        // a device that is connected stays with its server, whatever the argument says
        var saved = _settings.ReadServer() ?? DaraClientOptions.DefaultServerUrl;
        _status = new DeviceStatus(DeviceState.Starting, saved);
        ProposedServer = launch.Server ?? ServerAddress.Show(saved);
    }

    public event Action? Changed;

    public DeviceStatus Status => _status;
    public IReadOnlyList<InstallationView> Plugins => _client?.Plugins ?? [];
    public IReadOnlyList<ActivityEntry> Activity => _activity.Entries;
    public Guid? ClientId => _client?.ClientId;
    // what the address field of the first screen starts with
    public string ProposedServer { get; private set; }

    // goes on with the saved session. The page of the window calls it every time it loads, the start happens once
    public Task StartAsync()
    {
        lock (_gate)
            return _start ??= StartOnceAsync();
    }

    // the same start again, after the other program on the data folder ended
    public Task TryAgainAsync()
    {
        lock (_gate)
        {
            if (_start is null or { IsCompleted: true })
                _start = StartOnceAsync();
            return _start;
        }
    }

    // null when the device is signed in, else the sentence for the user
    public async Task<string?> SignInAsync(SignInForm form)
    {
        if (!ServerAddress.TryParse(form.Server, out var server, out var problem))
            return problem;

        var code = form.Code.Trim();
        if (code.Length == 0)
            return "Enter the code from the panel.";

        await _turn.WaitAsync(_closing.Token);
        try
        {
            ProposedServer = ServerAddress.Show(server);
            var client = await UseClientAsync(server, string.IsNullOrWhiteSpace(form.Name) ? null : form.Name.Trim());
            // before the code is spent: a session without its server would be lost
            _settings.SaveServer(server);

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            limit.CancelAfter(SignInLimit);
            var refusal = await SpendCodeAsync(client, code, form.IsNewDevice, limit.Token);
            if (refusal is not null)
                return SignInProblems.Of(refusal, server);

            Update(s => s with { State = DeviceState.SignedIn, Notice = null });
            await ReadNamesAsync(client);
            return null;
        }
        catch (InstanceInUseException)
        {
            await LeaveClientAsync();
            Update(s => s with { State = DeviceState.InstanceInUse });
            return null;
        }
        catch (Exception e) when (SignInProblems.Of(e, server) is { } sentence)
        {
            _logger.LogWarning("The sign-in at {Server} failed: {Message}", server, e.Message);
            return sentence;
        }
        finally
        {
            _turn.Release();
        }
    }

    // the device stays a client of the account, a login code brings it back; its plugins stop
    public async Task SignOutAsync()
    {
        await _turn.WaitAsync(_closing.Token);
        try
        {
            if (_client is { } client)
                await client.LogoutAsync(_closing.Token);
        }
        catch (Exception e) when (e is HttpRequestException or DaraApiException or OperationCanceledException)
        {
            // the session of this computer is gone in any case, the server ends its part when it expires
            _logger.LogWarning("The server did not hear about the sign-out: {Message}", e.Message);
        }
        finally
        {
            _turn.Release();
        }

        _activity.Clear();
        Update(s => s with { State = DeviceState.SignedOut, Name = null, Login = null, LastConnectedAt = null, Notice = null });
    }

    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        await _turn.WaitAsync();
        await LeaveClientAsync();
    }

    private async Task StartOnceAsync()
    {
        await _turn.WaitAsync(_closing.Token);
        try
        {
            Update(s => s with { State = DeviceState.Starting });
            var client = await UseClientAsync(_status.ServerUrl, _client?.Options.Name);
            var start = client.StartAsync(_closing.Token);
            await Task.WhenAny(start, Task.Delay(SavedSessionWait));
            if (client.IsSignedIn)
                Update(s => s with { State = DeviceState.SignedIn });

            var signedIn = await start;
            Update(s => s with { State = signedIn ? DeviceState.SignedIn : DeviceState.SignedOut });
        }
        catch (InstanceInUseException)
        {
            await LeaveClientAsync();
            Update(s => s with { State = DeviceState.InstanceInUse });
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            // the window closes before the first connection
        }
        catch (Exception e) when (SignInProblems.Of(e, _status.ServerUrl) is { } sentence)
        {
            _logger.LogWarning(e, "The saved session could not go on");
            Update(s => s with { State = DeviceState.SignedOut, Notice = sentence });
        }
        finally
        {
            _turn.Release();
        }
    }

    // null when the server took the code
    private static async Task<SignInResult?> SpendCodeAsync(DaraClient client, string code, bool isNewDevice, CancellationToken cancellationToken)
    {
        try
        {
            var result = isNewDevice
                ? await client.RegisterAsync(code, cancellationToken)
                : await client.LoginAsync(code, cancellationToken);
            return result.Succeeded ? null : result;
        }
        catch (OperationCanceledException) when (client.IsSignedIn)
        {
            // only the first connection took too long, the client keeps trying
            return null;
        }
    }

    private async Task<DaraClient> UseClientAsync(Uri server, string? name)
    {
        if (_client is { } current && current.Options.ServerUrl == server && current.Options.Name == name)
            return current;

        await LeaveClientAsync();
        var options = new DaraClientOptions(server, _dataFolder)
        {
            Kind = ClientKinds.PluginHost,
            AppType = "Pc",
            Name = name,
            PluginExecution = PluginExecutionMode.InProcess
        };
        var client = new DaraClient(options, _loggers);
        client.EventRaised += OnEvent;
        _client = client;
        Update(s => s with { ServerUrl = server });
        return client;
    }

    private async Task LeaveClientAsync()
    {
        if (_client is not { } client)
            return;

        _client = null;
        client.EventRaised -= OnEvent;
        await client.DisposeAsync();
    }

    private void OnEvent(DaraClientEvent seen)
    {
        _activity.Add(seen);
        switch (seen)
        {
            case ConnectionChanged { State: DaraConnectionState.Connected }:
                Update(s => s with { Link = ServerLink.Connected, LastConnectedAt = _time.GetLocalNow() });
                if (_client is { } client)
                    _ = ReadNamesAsync(client);
                break;
            case ConnectionChanged changed:
                // the time of the last connection is the end of it, not its start
                Update(s => s with
                {
                    Link = changed.State == DaraConnectionState.Reconnecting ? ServerLink.Reconnecting : ServerLink.Disconnected,
                    LastConnectedAt = s.Link == ServerLink.Connected ? _time.GetLocalNow() : s.LastConnectedAt
                });
                break;
            case SessionEnded ended:
                Update(s => s with
                {
                    State = DeviceState.SignedOut,
                    Notice = ended.Code is null ? null : "The server ended the session of this device. Connect it again with a new code."
                });
                break;
            case HubNotificationReceived { Payload: ClientRenamedNotification renamed } when renamed.ClientId == ClientId:
                Update(s => s with { Name = renamed.Name });
                break;
            case HubNotificationReceived { Payload: ClientPluginsChangedNotification changed } when changed.ClientId == ClientId:
            case PluginLoaded or PluginFailed or PluginRemoved:
                Changed?.Invoke();
                _ = ShowSyncedPluginsAsync();
                break;
            case HubNotificationReceived:
                break;
            default:
                Changed?.Invoke();
                break;
        }
    }

    // the list of the plugins is whole only after the synchronization, and its end is no event
    private async Task ShowSyncedPluginsAsync()
    {
        if (_client is not { } client)
            return;

        try
        {
            await client.WhenPluginsSyncedAsync(_closing.Token);
            Changed?.Invoke();
        }
        catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
        {
            // the window closes
        }
    }

    // names for the eye only, so a failure leaves them as they were
    private async Task ReadNamesAsync(DaraClient client)
    {
        try
        {
            var me = await client.Api.Clients.GetMeAsync(_closing.Token);
            var account = await client.Api.Account.GetAsync(_closing.Token);
            Update(s => s with { Name = me.Name, Login = account.Login });
        }
        catch (Exception e) when (e is HttpRequestException or DaraApiException or OperationCanceledException or ObjectDisposedException)
        {
            _logger.LogDebug("The name of the device could not be read: {Message}", e.Message);
        }
    }

    private void Update(Func<DeviceStatus, DeviceStatus> change)
    {
        lock (_gate)
            _status = change(_status);
        Changed?.Invoke();
    }
}

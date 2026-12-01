using Dara.Clients.Core.Events;
using Dara.Clients.Core.Session;
using Dara.Shared.Contracts;
using Dara.Shared.Contracts.Orchestration;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Core.Connection;

// the hub connection of the client: the notifications of IAppHubClient, a step of a plan (a method with a result,
// ClientMethods.ExecuteStep) and a token of the session on every (re)connect. Every method is registered by hand: the
// source generator of TypedSignalR.Client would flow into every project that uses this library and clash with its own
// copy there (CS0436), and it cannot register a method with a result anyway. When the server closes the connection (an expired token) or the automatic reconnect gives up, it starts
// again with growing pauses until it is stopped or the session ends
internal sealed class HubConnector : IAsyncDisposable
{
    private static readonly TimeSpan[] RestartDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    private readonly HubConnection _connection;
    private readonly ClientSession _session;
    private readonly Action<DaraClientEvent> _raise;
    private readonly Action _connected;
    private readonly ILogger _logger;
    // one start or stop at a time, the restart loop included
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource _stop = new();
    private Task? _restartLoop;

    public HubConnector(Uri hubUrl, ClientSession session, IAppHubClient notifications, Func<ExecuteStepRequest, ExecuteStepAck> executeStep,
        Action<DaraClientEvent> raise, Action connected, ILogger<HubConnector> logger)
    {
        _session = session;
        _raise = raise;
        _connected = connected;
        _logger = logger;

        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options => options.AccessTokenProvider = session.GetAccessTokenAsync)
            .WithKeepAliveInterval(Connections.ClientKeepAliveInterval)
            .WithServerTimeout(Connections.ClientServerTimeout)
            .WithAutomaticReconnect()
            .Build();
        RegisterNotifications(notifications);
        // the answer goes at once, the function runs later (TASK-ENG-046-A3): a slow handler would hold the next messages
        _connection.On<ExecuteStepRequest, ExecuteStepAck>(ClientMethods.ExecuteStep, executeStep);
        _connection.Reconnecting += error =>
        {
            _raise(new ConnectionChanged(DaraConnectionState.Reconnecting, error?.Message));
            return Task.CompletedTask;
        };
        _connection.Reconnected += _ =>
        {
            OnConnected();
            return Task.CompletedTask;
        };
        _connection.Closed += OnClosedAsync;
    }

    public bool IsConnected => _connection.State == HubConnectionState.Connected;

    // one attempt; a failure throws and starts nothing in the background
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_stop.IsCancellationRequested)
                _stop = new CancellationTokenSource();

            if (_connection.State != HubConnectionState.Disconnected)
                return;

            await _connection.StartAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        OnConnected();
    }

    // tries again with growing pauses until connected, stopped or signed out
    public void KeepConnectingInBackground()
    {
        if (_restartLoop is { IsCompleted: false })
            return;

        var stop = _stop.Token;
        _restartLoop = Task.Run(() => RestartLoopAsync(stop), CancellationToken.None);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _stop.CancelAsync();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await _connection.StopAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _connection.DisposeAsync();
        _stop.Dispose();
    }

    // each method of IAppHubClient by its name and parameter types, as TypedSignalR.Client would do it
    private void RegisterNotifications(IAppHubClient notifications)
    {
        foreach (var method in typeof(IAppHubClient).GetMethods())
        {
            var parameterTypes = method.GetParameters().Select(p => p.ParameterType).ToArray();
            _connection.On(method.Name, parameterTypes, (arguments, state) => (Task)method.Invoke(state, arguments)!, notifications);
        }
    }

    private void OnConnected()
    {
        _raise(new ConnectionChanged(DaraConnectionState.Connected, null));
        _connected();
    }

    private Task OnClosedAsync(Exception? error)
    {
        _raise(new ConnectionChanged(DaraConnectionState.Disconnected, error?.Message));
        if (!_stop.IsCancellationRequested && _session.IsSignedIn)
        {
            _logger.LogInformation("The connection closed ({Message}), connecting again", error?.Message ?? "by the server");
            KeepConnectingInBackground();
        }

        return Task.CompletedTask;
    }

    private async Task RestartLoopAsync(CancellationToken stop)
    {
        for (var attempt = 0; !stop.IsCancellationRequested && _session.IsSignedIn; attempt++)
        {
            try
            {
                await Task.Delay(RestartDelays[Math.Min(attempt, RestartDelays.Length - 1)], stop);
                await _gate.WaitAsync(stop);
                try
                {
                    if (_connection.State == HubConnectionState.Connected)
                        return;
                    if (_connection.State != HubConnectionState.Disconnected)
                        continue;

                    await _connection.StartAsync(stop);
                }
                finally
                {
                    _gate.Release();
                }

                OnConnected();
                return;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                _logger.LogWarning("Could not connect again: {Message}", e.Message);
            }
        }
    }
}

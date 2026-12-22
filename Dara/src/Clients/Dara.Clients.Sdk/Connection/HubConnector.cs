using System.Diagnostics;
using System.Net;
using System.Runtime.ExceptionServices;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Session;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Connection;

// the hub connection of the client: the signals of IAppHubClient with the token of the session in the header. One own
// loop keeps it up instead of the automatic reconnect of SignalR, which gives up after four tries and never retries the
// first start: after every closed connection (a revoked client, an expired token, a broken network) and every failed try
// it waits 0, 1, 2, 5, 10 and then 30 s, and the pauses start again from 0 only after a connection that held for 30 s, so
// a server that drops every new connection is not called in a tight loop; a try refused with 401 first refreshes the
// session, and a refused refresh (the session is over) stops the loop. Every method is registered by hand: the source generator of TypedSignalR.Client would
// flow into every project that uses this library and clash with its own copy there (CS0436)
internal sealed class HubConnector : IAsyncDisposable
{
    private const string SessionOver = "the session is over";

    private static readonly TimeSpan[] Pauses =
    [
        TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30)
    ];

    private static readonly TimeSpan StableAfter = TimeSpan.FromSeconds(30);

    private readonly HubConnection _connection;
    private readonly ClientSession _session;
    private readonly Action<DaraClientEvent> _raise;
    private readonly Action _connected;
    private readonly ILogger _logger;
    // one start or stop of the loop at a time
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _stateLock = new();
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;
    // the outcome of the next try (null when it connected) for the app that waits in ConnectAsync
    private TaskCompletionSource<Exception?> _tried = NewSignal<Exception?>();
    // cuts the pause of the loop short when the app asks to connect now
    private TaskCompletionSource _wake = NewSignal();
    // set by Closed of the current connection
    private TaskCompletionSource<Exception?> _closed = NewSignal<Exception?>();
    private DaraConnectionState _state = DaraConnectionState.Disconnected;
    // the token of the last try: a 401 refreshes the session only when no one else refreshed it in the meantime
    private string? _lastToken;

    public HubConnector(Uri hubUrl, ClientSession session, IAppHubClient notifications, Action<DaraClientEvent> raise, Action connected,
        ILogger<HubConnector> logger)
    {
        _session = session;
        _raise = raise;
        _connected = connected;
        _logger = logger;

        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options => options.AccessTokenProvider = GetAccessTokenAsync)
            .WithKeepAliveInterval(HubSettings.ClientKeepAliveInterval)
            .WithServerTimeout(HubSettings.ClientServerTimeout)
            .Build();
        RegisterNotifications(notifications);
        _connection.Closed += error =>
        {
            Volatile.Read(ref _closed).TrySetResult(error);
            return Task.CompletedTask;
        };
    }

    public bool IsConnected => _connection.State == HubConnectionState.Connected;

    // starts the loop when it is stopped, asks it to try now and waits for that try; a failed try throws its error while
    // the loop goes on trying in the background
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        Task<Exception?> tried;
        Task loop;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
                return;

            tried = Volatile.Read(ref _tried).Task;
            if (_loop.IsCompleted)
            {
                _stop?.Dispose();
                _stop = new CancellationTokenSource();
                var stop = _stop.Token;
                _loop = Task.Run(() => RunAsync(stop), CancellationToken.None);
            }
            else
            {
                Volatile.Read(ref _wake).TrySetResult();
            }

            loop = _loop;
        }
        finally
        {
            _gate.Release();
        }

        await Task.WhenAny(tried, loop).WaitAsync(cancellationToken);
        if (!tried.IsCompleted)
            throw new InvalidOperationException(SessionOver);

        var error = await tried;
        if (error != null)
            ExceptionDispatchInfo.Throw(error);
    }

    // stops the loop and closes the connection
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await StopLoopAsync();
            await _connection.StopAsync(cancellationToken);
            ChangeState(DaraConnectionState.Disconnected, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopLoopAsync();
        await _connection.DisposeAsync();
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

    private async Task<string?> GetAccessTokenAsync()
    {
        var token = await _session.GetAccessTokenAsync();
        Volatile.Write(ref _lastToken, token);
        return token;
    }

    private async Task StopLoopAsync()
    {
        var stop = _stop;
        if (stop is null)
            return;

        await stop.CancelAsync();
        try
        {
            await _loop;
        }
        catch (Exception e)
        {
            _logger.LogWarning("The connection loop ended with an error: {Message}", e.Message);
        }

        stop.Dispose();
        _stop = null;
    }

    private async Task RunAsync(CancellationToken stop)
    {
        string? endReason = null;
        try
        {
            for (var pause = 0; !stop.IsCancellationRequested;)
            {
                await PauseAsync(Pauses[Math.Min(pause, Pauses.Length - 1)], stop);
                if (!_session.IsSignedIn)
                {
                    endReason = SessionOver;
                    return;
                }

                var closed = NewSignal<Exception?>();
                Volatile.Write(ref _closed, closed);
                var error = await TryStartAsync(stop);
                Interlocked.Exchange(ref _tried, NewSignal<Exception?>()).TrySetResult(error);

                if (error is null)
                {
                    var connectedAt = Stopwatch.GetTimestamp();
                    ChangeState(DaraConnectionState.Connected, null);
                    _connected();
                    var closedBy = await closed.Task.WaitAsync(stop);
                    var reason = closedBy?.Message ?? "the server closed the connection";
                    _logger.LogInformation("The connection closed ({Message}), connecting again", reason);
                    ChangeState(DaraConnectionState.Reconnecting, reason);
                    pause = Stopwatch.GetElapsedTime(connectedAt) >= StableAfter ? 0 : pause + 1;
                    continue;
                }

                if (!_session.IsSignedIn || (IsUnauthorized(error) && !await RefreshAfterRefusalAsync(stop)))
                {
                    endReason = SessionOver;
                    return;
                }

                _logger.LogWarning("Could not connect: {Message}", error.Message);
                ChangeState(DaraConnectionState.Reconnecting, error.Message);
                pause++;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        finally
        {
            // the app waiting for a try that will not come
            var pending = Interlocked.Exchange(ref _tried, NewSignal<Exception?>());
            if (endReason is null)
            {
                pending.TrySetCanceled(CancellationToken.None);
            }
            else
            {
                pending.TrySetException(new InvalidOperationException(endReason));
                _logger.LogInformation("The connection loop stopped: {Reason}", endReason);
                ChangeState(DaraConnectionState.Disconnected, endReason);
            }
        }
    }

    // the pause before a try; ConnectAsync cuts it short
    private async Task PauseAsync(TimeSpan pause, CancellationToken stop)
    {
        var wake = Volatile.Read(ref _wake);
        if (pause > TimeSpan.Zero && !wake.Task.IsCompleted)
            await Task.WhenAny(Task.Delay(pause, stop), wake.Task);

        stop.ThrowIfCancellationRequested();
        if (wake.Task.IsCompleted)
            Volatile.Write(ref _wake, NewSignal());
    }

    private async Task<Exception?> TryStartAsync(CancellationToken stop)
    {
        try
        {
            await _connection.StartAsync(stop);
            return null;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    // the hub refused the token: one refresh unless another request refreshed it already; false when the session is over.
    // A server that cannot be reached keeps the session for the next try
    private async Task<bool> RefreshAfterRefusalAsync(CancellationToken stop)
    {
        var rejected = Volatile.Read(ref _lastToken);
        if (rejected is null)
            return _session.IsSignedIn;

        try
        {
            return await _session.ForceRefreshAsync(rejected, stop) != null;
        }
        catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException && !stop.IsCancellationRequested)
        {
            _logger.LogWarning("Could not refresh the session: {Message}", e.Message);
            return _session.IsSignedIn;
        }
    }

    private static bool IsUnauthorized(Exception error)
    {
        for (var e = error; e != null; e = e.InnerException)
        {
            if (e is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized })
                return true;
        }

        return false;
    }

    // one event per change of the state, not one per failed try
    private void ChangeState(DaraConnectionState state, string? detail)
    {
        lock (_stateLock)
        {
            if (_state == state)
                return;

            _state = state;
        }

        _raise(new ConnectionChanged(state, detail));
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static TaskCompletionSource<T> NewSignal<T>()
    {
        return new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

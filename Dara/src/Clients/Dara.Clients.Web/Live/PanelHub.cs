using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Session;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Web.Live;

// the hub /app of the signed-in panel with the cookie of the page, and ?actAs= while the panel acts for another client.
// One own loop keeps it up instead of the automatic reconnect of SignalR: it tries after 0, 2, 5, 10 and then every 30 s,
// builds a new connection for every try (so a change of the acting client takes the new actAs) and raises Resynced after
// every connection, because signals sent during a break are lost and the pages read their state again. When the host
// closes the connection (a revoked client, a lost permission, an expired session) the loop asks GET /account (401: the
// transport signs the panel out and opens the login page, the loop ends) and, while acting, GET /clients/me with the
// header (a refusal goes back to the main client with one message); then it connects again
public sealed class PanelHub(
    NavigationManager navigation,
    PanelHubEvents events,
    ActingClientState acting,
    AccountApi accounts,
    ClientsApi clients,
    ToastService toasts,
    ILogger<PanelHub> logger) : IAsyncDisposable
{
    private static readonly TimeSpan[] Pauses =
    [
        TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)
    ];

    private CancellationTokenSource? stop;
    private Task loop = Task.CompletedTask;
    private HubConnection? connection;
    // cuts a pause short when the acting client changes
    private TaskCompletionSource wake = NewSignal();
    // the connection is closed on purpose to connect again with another actAs
    private bool switching;
    // the acting client of the current connection (null: the main client)
    private Guid? connectedAs;

    public HubState State { get; private set; } = HubState.Disconnected;
    public DateTimeOffset? LastConnectedAt { get; private set; }
    public event Action? StateChanged;
    // after every connection: read the visible state over http again
    public event Action? Resynced;

    // starts the loop once; MainLayout calls it after the sign-in
    public void Start()
    {
        if (!loop.IsCompleted)
            return;

        // a loop that ended by itself (the session was over) leaves its token and its handler behind
        stop?.Dispose();
        stop = new CancellationTokenSource();
        acting.Changed -= OnActingChanged;
        acting.Changed += OnActingChanged;
        ChangeState(HubState.Connecting);
        loop = RunAsync(stop.Token);
    }

    // stops the loop and closes the connection (sign-out)
    public async Task StopAsync()
    {
        acting.Changed -= OnActingChanged;
        var current = stop;
        if (current is null)
            return;

        stop = null;
        current.Cancel();
        try
        {
            await loop;
        }
        catch (Exception e)
        {
            logger.LogWarning("The hub loop ended with an error: {Message}", e.Message);
        }

        current.Dispose();
        await CloseConnectionAsync();
        ChangeState(HubState.Disconnected);
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            for (var failures = 0; !token.IsCancellationRequested;)
            {
                await PauseAsync(Pauses[Math.Min(failures, Pauses.Length - 1)], token);

                var closed = NewSignal<Exception?>();
                var error = await TryConnectAsync(closed, token);
                if (error is not null)
                {
                    failures++;
                    logger.LogInformation("The hub refused or could not be reached: {Message}", error.Message);
                    // no connection after the tries at 0, 2, 5 and 10 s: offline, the loop goes on every 30 s
                    if (failures >= Pauses.Length - 1)
                        ChangeState(HubState.Disconnected);
                    if (await SessionEndedAsync(token))
                        break;
                    continue;
                }

                failures = 0;
                LastConnectedAt = DateTimeOffset.Now;
                ChangeState(HubState.Connected);
                Notify(Resynced);
                // the acting client changed while this connection started: connect again with the new actAs
                if (connectedAs != acting.ActingClientId)
                    OnActingChanged();

                var reason = await closed.Task.WaitAsync(token);
                if (switching)
                {
                    switching = false;
                    continue;
                }

                logger.LogInformation("The hub closed the connection: {Message}", reason?.Message ?? "no reason");
                ChangeState(HubState.Reconnecting);
                if (await SessionEndedAsync(token))
                    break;
            }

            // the session is over: the transport has opened the login page
            ChangeState(HubState.Disconnected);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
    }

    // one try with a new connection on the current acting client; null when connected
    private async Task<Exception?> TryConnectAsync(TaskCompletionSource<Exception?> closed, CancellationToken token)
    {
        await CloseConnectionAsync();

        connectedAs = acting.ActingClientId;
        var query = connectedAs is { } clientId ? $"?{HubSettings.ActAsQuery}={clientId}" : "";
        var url = navigation.ToAbsoluteUri(HubSettings.Name + query);
        var next = new HubConnectionBuilder()
            .WithUrl(url)
            .WithKeepAliveInterval(HubSettings.ClientKeepAliveInterval)
            .WithServerTimeout(HubSettings.ClientServerTimeout)
            .Build();
        events.Register(next);
        next.Closed += error =>
        {
            closed.TrySetResult(error);
            return Task.CompletedTask;
        };
        connection = next;

        try
        {
            await next.StartAsync(token);
            return null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    // after a closed or refused connection: true when the session is over; a refused acting client goes back to the main one
    private async Task<bool> SessionEndedAsync(CancellationToken token)
    {
        var account = await accounts.GetAsync(token);
        if (account.Status == 401)
            return true;
        if (!account.Ok || acting.ActingClient is not { } client)
            return false;

        var me = await clients.GetMeAsync(client.ClientId, token);
        if (me.Problem is { } problem && problem.Status is >= 400 and < 500 && acting.ActingClientId == client.ClientId)
        {
            acting.Reset();
            toasts.Info($"The panel stopped acting as {client.Name}: {problem.Message}");
        }

        return false;
    }

    // the panel acts for another client now (or for its own again): connect again at once with the new actAs
    private void OnActingChanged()
    {
        wake.TrySetResult();
        if (connection is { State: HubConnectionState.Connected } current)
        {
            switching = true;
            _ = current.StopAsync();
        }
    }

    private async Task PauseAsync(TimeSpan pause, CancellationToken token)
    {
        if (pause > TimeSpan.Zero && !wake.Task.IsCompleted)
            await Task.WhenAny(Task.Delay(pause, token), wake.Task);

        token.ThrowIfCancellationRequested();
        if (wake.Task.IsCompleted)
            wake = NewSignal();
        if (State == HubState.Connected)
            ChangeState(HubState.Reconnecting);
    }

    private async Task CloseConnectionAsync()
    {
        var current = connection;
        connection = null;
        if (current is null)
            return;

        try
        {
            await current.DisposeAsync();
        }
        catch (Exception e)
        {
            logger.LogInformation("Closing the hub connection failed: {Message}", e.Message);
        }
    }

    private void ChangeState(HubState state)
    {
        if (State == state)
            return;

        State = state;
        Notify(StateChanged);
    }

    // a page that throws in its handler must not end the loop
    private void Notify(Action? handlers)
    {
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList().Cast<Action>())
        {
            try
            {
                handler();
            }
            catch (Exception e)
            {
                logger.LogWarning("A handler of the hub failed: {Message}", e.Message);
            }
        }
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TaskCompletionSource<T> NewSignal<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

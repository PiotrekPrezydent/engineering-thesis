using System.Collections.Concurrent;
using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;
using Dara.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Dara.Api.IntegrationTests.Hosting;

// a connection to the hub that remembers the signals it got
public sealed class HubListener : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private readonly ConcurrentQueue<object> _signals = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HubListener(HubConnection connection)
    {
        _connection = connection;
        _connection.Closed += _ =>
        {
            _closed.TrySetResult();
            return Task.CompletedTask;
        };

        Record<ClientRegisteredNotification>(nameof(IAppHubClient.OnClientRegistered));
        Record<ClientRenamedNotification>(nameof(IAppHubClient.OnClientRenamed));
        Record<ClientRevokedNotification>(nameof(IAppHubClient.OnClientRevoked));
        Record<GroupCreatedNotification>(nameof(IAppHubClient.OnGroupCreated));
        Record<GroupMessageReceivedNotification>(nameof(IAppHubClient.OnGroupMessageReceived));
        Record<ToolCallAssignedNotification>(nameof(IAppHubClient.OnToolCallAssigned));
    }

    public IReadOnlyList<object> Signals => _signals.ToArray();
    public bool IsOpen => _connection.State == HubConnectionState.Connected;

    // actAs goes in the query like in a browser, which cannot set the headers of a WebSocket
    public static async Task<HubListener> ConnectAsync(Caller caller, HttpTransportType transport = HttpTransportType.WebSockets, Guid? actAs = null)
    {
        var url = new Uri(caller.Http.BaseAddress!, HubSettings.Name + (actAs is null ? "" : $"?{HubSettings.ActAsQuery}={actAs}"));
        var listener = new HubListener(new HubConnectionBuilder()
            .WithUrl(url, transport, options =>
            {
                foreach (var (name, value) in caller.Headers())
                    options.Headers[name] = value;
            })
            .Build());

        try
        {
            await listener._connection.StartAsync(TestContext.Current.CancellationToken);
            await listener.WaitUntilTheHubKnowsItAsync();
            return listener;
        }
        catch
        {
            await listener.DisposeAsync();
            throw;
        }
    }

    public Task WaitForAsync(object signal)
    {
        return Eventually.WaitUntilAsync(() => Task.FromResult(_signals.Contains(signal)), $"the signal {signal}");
    }

    public Task WaitUntilClosedAsync()
    {
        return _closed.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    // the start ends with the handshake, while the hub may still be adding the connection. It answers calls only after
    // that, also a call of a method it does not have
    private async Task WaitUntilTheHubKnowsItAsync()
    {
        await Assert.ThrowsAsync<HubException>(() => _connection.InvokeAsync("NoSuchMethod", TestContext.Current.CancellationToken));
    }

    private void Record<TNotification>(string method) where TNotification : notnull
    {
        _connection.On<TNotification>(method, notification => _signals.Enqueue(notification));
    }
}

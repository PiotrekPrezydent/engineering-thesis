using System.Collections.Concurrent;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Identity.IntegrationTests;

// the changes of a client leave identity through the outbox as Client* events; groups and plugins build
// their projections of the client from them
public class ClientEventsTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task EveryChangeOfAClientIsPublishedWithItsAccount()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var recorder = new Recorder();
        host.EventBus.Subscribe<ClientRegisteredIntegrationEvent>(recorder);
        host.EventBus.Subscribe<ClientRenamedIntegrationEvent>(recorder);
        host.EventBus.Subscribe<ClientRevokedIntegrationEvent>(recorder);
        var userId = await host.RegisterAsync("alice");

        var client = await host.RegisterClientAsync(userId, "phone");
        await host.ExecuteAsync(new RenameClientCommand(userId, client.ClientId, "Alice-Phone"));
        await host.ExecuteAsync(new RevokeClientCommand(userId, client.ClientId));

        var main = await recorder.WaitForAsync<ClientRegisteredIntegrationEvent>(e => e.IsMain);
        Assert.Equal((userId, "Basic"), (main.UserId, main.Kind));
        var registered = await recorder.WaitForAsync<ClientRegisteredIntegrationEvent>(e => !e.IsMain);
        Assert.Equal((client.ClientId, userId, "PluginHost", "Phone 1"), (registered.ClientId, registered.UserId, registered.Kind, registered.Name));
        var renamed = await recorder.WaitForAsync<ClientRenamedIntegrationEvent>();
        Assert.Equal((client.ClientId, userId, "Alice-Phone"), (renamed.ClientId, renamed.UserId, renamed.Name));
        var revoked = await recorder.WaitForAsync<ClientRevokedIntegrationEvent>();
        Assert.Equal((client.ClientId, userId, "PluginHost"), (revoked.ClientId, revoked.UserId, revoked.Kind));
    }

    // a rename to the same name publishes nothing
    [Fact]
    public async Task AChangeThatChangesNothingIsNotPublished()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var recorder = new Recorder();
        host.EventBus.Subscribe<ClientRegisteredIntegrationEvent>(recorder);
        host.EventBus.Subscribe<ClientRenamedIntegrationEvent>(recorder);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId, "pc", "Desk");

        await host.ExecuteAsync(new RenameClientCommand(userId, client.ClientId, " Desk "));
        await recorder.WaitForAsync<ClientRegisteredIntegrationEvent>(e => !e.IsMain);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(recorder.Events, e => e is ClientRenamedIntegrationEvent);
    }

    private class Recorder :
        IIntegrationEventHandler<ClientRegisteredIntegrationEvent>,
        IIntegrationEventHandler<ClientRenamedIntegrationEvent>,
        IIntegrationEventHandler<ClientRevokedIntegrationEvent>
    {
        public ConcurrentQueue<IIntegrationEvent> Events { get; } = new();

        public Task HandleAsync(ClientRegisteredIntegrationEvent integrationEvent) => Record(integrationEvent);
        public Task HandleAsync(ClientRenamedIntegrationEvent integrationEvent) => Record(integrationEvent);
        public Task HandleAsync(ClientRevokedIntegrationEvent integrationEvent) => Record(integrationEvent);

        public async Task<TEvent> WaitForAsync<TEvent>(Func<TEvent, bool>? matches = null)
        {
            using var timeout = new CancellationTokenSource(Timeout);
            while (true)
            {
                var found = Events.OfType<TEvent>().FirstOrDefault(e => matches == null || matches(e));
                if (found != null)
                    return found;

                try
                {
                    await Task.Delay(25, timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new TimeoutException($"not published within {Timeout.TotalSeconds} s: {typeof(TEvent).Name}");
                }
            }
        }

        private Task Record(IIntegrationEvent integrationEvent)
        {
            Events.Enqueue(integrationEvent);
            return Task.CompletedTask;
        }
    }
}

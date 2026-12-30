using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Testing;

namespace Dara.Modules.Identity.IntegrationTests;

// the changes of a client leave identity through the outbox as Client* events; groups and plugins build
// their projections of the client from them
public class ClientEventsTests
{
    [Fact]
    public async Task EveryChangeOfAClientIsPublishedWithItsAccount()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var published = Record(host);
        var alice = await host.RegisterAsync("alice");
        var panel = (await host.SignInAccountAsync("alice")).MainClientId;

        var phone = (await host.RegisterClientAsync(alice, "phone")).ClientId;
        await host.ExecuteAsync(new RenameClientCommand(alice, phone, " Alice-Phone "));
        await host.ExecuteAsync(new RevokeClientCommand(alice, phone));
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        // nothing promises the order of the events of two clients
        Assert.Equal([(panel, alice, "Basic", "alice", true), (phone, alice, "PluginHost", "Phone 1", false)],
            published.Of<ClientRegisteredIntegrationEvent>().OrderByDescending(e => e.IsMain).Select(e => (e.ClientId, e.UserId, e.Kind, e.Name, e.IsMain)));
        Assert.Equal([(phone, alice, "Alice-Phone")], published.Of<ClientRenamedIntegrationEvent>().Select(e => (e.ClientId, e.UserId, e.Name)));
        Assert.Equal([(phone, alice, "PluginHost", panel)], published.Of<ClientRevokedIntegrationEvent>().Select(e => (e.ClientId, e.UserId, e.Kind, e.MainClientId)));
    }

    // a client that gets an event reads when the change happened
    [Fact]
    public async Task EventCarriesTheTimeOfTheChange()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var published = Record(host);
        var alice = await host.RegisterAsync("alice");
        var phone = (await host.RegisterClientAsync(alice, "phone")).ClientId;

        host.Clock.Advance(TimeSpan.FromDays(1));
        await host.ExecuteAsync(new RenameClientCommand(alice, phone, "Alice-Phone"));
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        // an event is raised a moment before its save
        var renamed = Assert.Single(published.Of<ClientRenamedIntegrationEvent>());
        Assert.InRange(renamed.OccurredOn, host.Now.AddMinutes(-1), host.Now);
    }

    // the events may come in another order, so a reader needs the number to tell the newer name
    [Fact]
    public async Task LaterNameHasAHigherNumber()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var published = Record(host);
        var alice = await host.RegisterAsync("alice");
        var phone = (await host.RegisterClientAsync(alice, "phone")).ClientId;

        await host.ExecuteAsync(new RenameClientCommand(alice, phone, "First"));
        await host.ExecuteAsync(new RenameClientCommand(alice, phone, "Second"));
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        var events = published.Of<ClientRenamedIntegrationEvent>();
        Assert.True(events.Single(e => e.Name == "Second").SourceSequence > events.Single(e => e.Name == "First").SourceSequence);
    }

    [Fact]
    public async Task RenameToTheSameNameIsNotPublished()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var published = Record(host);
        var alice = await host.RegisterAsync("alice");
        var computer = (await host.RegisterClientAsync(alice, "pc", "Desk")).ClientId;

        await host.ExecuteAsync(new RenameClientCommand(alice, computer, " Desk "));
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, published.Of<ClientRegisteredIntegrationEvent>().Count);
        Assert.Empty(published.Of<ClientRenamedIntegrationEvent>());
    }

    private static PublishedEvents Record(IdentityModuleHost host) => new PublishedEvents()
        .Record<ClientRegisteredIntegrationEvent>(host.EventBus)
        .Record<ClientRenamedIntegrationEvent>(host.EventBus)
        .Record<ClientRevokedIntegrationEvent>(host.EventBus);
}

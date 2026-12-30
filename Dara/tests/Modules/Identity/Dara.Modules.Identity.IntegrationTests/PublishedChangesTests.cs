using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Testing;

namespace Dara.Modules.Identity.IntegrationTests;

// what the other modules learn about accounts: authorization builds the rights of a client only from these relations, so
// the names are written out here and not taken from the module
public class PublishedChangesTests
{
    [Fact]
    public async Task NewAccountIsManagedByItsPanel()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var published = new PublishedEvents().Record<RelationTuplesChangedIntegrationEvent>(host.EventBus);

        var alice = await host.RegisterAsync("alice");
        var panel = (await host.SignInAccountAsync("alice")).MainClientId;

        Assert.Equal([new RelationChange(RelationChangeKind.Add, "user", alice, "main_panel", "client", panel)], await ReadChangesAsync(host, published));
    }

    [Fact]
    public async Task DeviceBelongsToItsAccountUntilItIsRevoked()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        var published = new PublishedEvents().Record<RelationTuplesChangedIntegrationEvent>(host.EventBus);

        var phone = (await host.RegisterClientAsync(alice, "phone")).ClientId;
        RelationChange[] added =
        [
            new(RelationChangeKind.Add, "user", alice, "authorized_client", "client", phone),
            new(RelationChangeKind.Add, "client", phone, "controlled_by", "user", alice)
        ];
        Assert.Equal(added, await ReadChangesAsync(host, published));

        // a new name changes no rights
        await host.ExecuteAsync(new RenameClientCommand(alice, phone, "Phone"));
        Assert.Equal(added, await ReadChangesAsync(host, published));

        await host.ExecuteAsync(new RevokeClientCommand(alice, phone));
        Assert.Equal([.. added, new RelationChange(RelationChangeKind.RemoveObject, "client", phone)], await ReadChangesAsync(host, published));
    }

    private static async Task<List<RelationChange>> ReadChangesAsync(IdentityModuleHost host, PublishedEvents published)
    {
        await host.Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return published.Of<RelationTuplesChangedIntegrationEvent>().SelectMany(e => e.Changes).ToList();
    }
}

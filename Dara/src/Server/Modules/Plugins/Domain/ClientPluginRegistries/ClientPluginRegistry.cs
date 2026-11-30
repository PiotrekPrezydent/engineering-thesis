using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Events;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Rules;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

namespace Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;

// plugins of one client, guards one installation per plugin and the subscription rule; the command that changes the
// registry creates and removes its installations in the same save
public class ClientPluginRegistry : Entity, IAggregateRoot
{
    public ClientId Id { get; private set; }

    // the account the client belongs to
    public UserId OwnerId { get; private set; }

    // the collection is kept, so a whole collection leaves without loading plugins
    public IReadOnlyList<RegisteredPlugin> Plugins => _plugins.AsReadOnly();
    private List<RegisteredPlugin> _plugins;

    // ef core fills the properties
#pragma warning disable CS8618
    private ClientPluginRegistry() { }
#pragma warning restore CS8618

    private ClientPluginRegistry(ClientId clientId, UserId ownerId)
    {
        Id = clientId;
        OwnerId = ownerId;
        _plugins = [];
    }

    // on UserClientRegistered from identity
    public static ClientPluginRegistry Create(ClientId clientId, UserId ownerId)
    {
        return new ClientPluginRegistry(clientId, ownerId);
    }

    // owner is the subscriber of the client's owner, not of the person who clicks; the handler adds the installation
    public PluginInstallation AddPlugin(Plugin plugin, CollectionSubscriber owner)
    {
        CheckRule(new SubscriberMustBeClientOwnerRule(OwnerId, owner.Id));
        CheckRule(new PluginMustComeFromSubscribedCollectionRule(owner, plugin.CollectionId));
        CheckRule(new PluginMustNotBeRemovedRule(plugin.IsRemoved));
        CheckRule(new PluginCannotBeAddedTwiceRule(_plugins, plugin.Id));

        _plugins.Add(new RegisteredPlugin(plugin.Id, plugin.CollectionId));
        AddDomainEvent(new PluginAddedToClientDomainEvent(Id, plugin.Id));

        return PluginInstallation.Create(Id, plugin);
    }

    // client installations are the installations of this client the handler loaded; the handler deletes the returned ones
    public IReadOnlyList<PluginInstallation> RemovePlugin(PluginId pluginId, IReadOnlyList<PluginInstallation> clientInstallations)
    {
        CheckRule(new PluginMustBeOnClientRule(_plugins, pluginId));

        return Remove([pluginId], clientInstallations);
    }

    // after the owner unsubscribed the collection
    public IReadOnlyList<PluginInstallation> RemoveCollection(PluginCollectionId collectionId, IReadOnlyList<PluginInstallation> clientInstallations)
    {
        var pluginIds = _plugins.Where(p => p.CollectionId == collectionId).Select(p => p.PluginId).ToList();

        return Remove(pluginIds, clientInstallations);
    }

    // on UserClientRevoked, every installation of the client goes
    public IReadOnlyList<PluginInstallation> RemoveAll(IReadOnlyList<PluginInstallation> clientInstallations)
    {
        return Remove(_plugins.Select(p => p.PluginId).ToList(), clientInstallations);
    }

    // each removed installation raises its version and publishes an empty state
    private List<PluginInstallation> Remove(IReadOnlyList<PluginId> pluginIds, IReadOnlyList<PluginInstallation> clientInstallations)
    {
        var removed = clientInstallations
            .Where(i => i.ClientId == Id && pluginIds.Contains(i.PluginId))
            .ToList();

        foreach (var pluginId in pluginIds)
        {
            _plugins.RemoveAll(p => p.PluginId == pluginId);
            AddDomainEvent(new PluginRemovedFromClientDomainEvent(Id, pluginId));
        }

        foreach (var installation in removed)
        {
            installation.Remove();
        }

        return removed;
    }
}

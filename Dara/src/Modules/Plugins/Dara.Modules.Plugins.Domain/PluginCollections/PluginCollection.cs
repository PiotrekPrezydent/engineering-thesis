using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginCollections.Events;
using Dara.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Rules;

namespace Dara.Modules.Plugins.Domain.PluginCollections;

// plugins someone manages and others subscribe; any account may subscribe a collection, its creator owns it (relations
// published to Authorization)
public class PluginCollection : Entity, IAggregateRoot
{
    public PluginCollectionId Id { get; private set; }

    public UserId CreatorId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    // a collection of the server, every new account subscribes it
    public bool IsDefault { get; private set; }

    // where new releases of its plugins are stored, older releases keep their own place
    public FileStorageServerId FileStorageServerId { get; private set; }

    // the folder of the collection on that server: server/<id> for a default collection, users/<creator>/<id> otherwise
    public string ContainerPath { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginCollection() { }
#pragma warning restore CS8618

    private PluginCollection(UserId creatorId, string name, string? description, FileStorageServer storageServer, bool isDefault)
    {
        CheckRule(new CollectionNameMustBeProvidedRule(name));

        Id = new PluginCollectionId(Guid.NewGuid());
        CreatorId = creatorId;
        Name = name.Trim();
        Description = description;
        IsDefault = isDefault;
        FileStorageServerId = storageServer.Id;
        ContainerPath = isDefault ? $"server/{Id.Value}" : $"users/{creatorId.Value}/{Id.Value}";

        // the creator subscribes it at once
        AddDomainEvent(new CollectionCreatedDomainEvent(Id, CreatorId, FileStorageServerId));
    }

    public static PluginCollection Create(UserId creatorId, string name, string? description, FileStorageServer storageServer,
        bool isDefault = false)
    {
        return new PluginCollection(creatorId, name, description, storageServer, isDefault);
    }

    // collection plugins are the plugins of this collection the handler loaded, removed ones free their names; the
    // creator is the account that adds it, the creator of the collection when none is given
    public Plugin AddPlugin(IReadOnlyList<Plugin> collectionPlugins, string name, AssemblyContents contents, UserId? creatorId = null)
    {
        CheckRule(new PluginNameMustBeProvidedRule(name));
        CheckRule(new PluginNameMustBeUniqueInCollectionRule(collectionPlugins.Where(p => p.CollectionId == Id).ToList(), name));

        return Plugin.Create(this, creatorId ?? CreatorId, name, contents);
    }
}

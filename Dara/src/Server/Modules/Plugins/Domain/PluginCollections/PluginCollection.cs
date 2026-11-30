using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Events;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections;

// plugins someone manages and others subscribe; every collection is public until authorization comes
public class PluginCollection : Entity, IAggregateRoot
{
    public PluginCollectionId Id { get; private set; }

    public UserId CreatorId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    // a collection of the server, every new account subscribes it
    public bool IsDefault { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginCollection() { }
#pragma warning restore CS8618

    private PluginCollection(UserId creatorId, string name, string? description, bool isDefault)
    {
        CheckRule(new CollectionNameMustBeProvidedRule(name));

        Id = new PluginCollectionId(Guid.NewGuid());
        CreatorId = creatorId;
        Name = name.Trim();
        Description = description;
        IsDefault = isDefault;

        // the creator subscribes it at once
        AddDomainEvent(new CollectionCreatedDomainEvent(Id, CreatorId));
    }

    public static PluginCollection Create(UserId creatorId, string name, string? description, bool isDefault = false)
    {
        return new PluginCollection(creatorId, name, description, isDefault);
    }

    // collection plugins are the plugins of this collection the handler loaded, removed ones free their names
    public Plugin AddPlugin(IReadOnlyList<Plugin> collectionPlugins, string name, AssemblyContents contents)
    {
        CheckRule(new PluginNameMustBeProvidedRule(name));
        CheckRule(new PluginNameMustBeUniqueInCollectionRule(collectionPlugins.Where(p => p.CollectionId == Id).ToList(), name));

        return Plugin.Create(Id, name, contents);
    }
}

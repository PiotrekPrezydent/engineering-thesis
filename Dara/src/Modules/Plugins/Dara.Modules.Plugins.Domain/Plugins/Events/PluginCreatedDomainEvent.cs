using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// the plugin belongs to its collection for good (published as a relation after the save)
public record PluginCreatedDomainEvent(PluginId PluginId, PluginCollectionId CollectionId) : DomainEventBase;

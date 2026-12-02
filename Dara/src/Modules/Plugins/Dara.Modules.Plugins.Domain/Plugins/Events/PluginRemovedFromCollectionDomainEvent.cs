using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.Plugins.Events;

// every client loses the plugin after the save
public record PluginRemovedFromCollectionDomainEvent(PluginId PluginId, PluginCollectionId CollectionId) : DomainEventBase;

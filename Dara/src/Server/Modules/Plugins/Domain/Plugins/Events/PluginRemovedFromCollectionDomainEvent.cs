using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Events;

// every client loses the plugin after the save
public record PluginRemovedFromCollectionDomainEvent(PluginId PluginId, PluginCollectionId CollectionId) : DomainEventBase;
